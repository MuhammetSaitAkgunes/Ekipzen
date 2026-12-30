using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Expiry;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Reminders;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Reminders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ekipzen.Infrastructure.Notifications;

/// <summary>
/// Okunan firmalardan bugün gidecek iletileri kurar: kime, hangi türler, hangi metin. Firmanın yetkilisine firma başına, müşavire
/// bütün firmaları için tek ileti çıkar. Hiçbir şey yazmaz ve göndermez.
/// </summary>
public sealed class ReminderPlanner(PlatformDbContext platform, IConfiguration configuration)
{
    /// <summary>
    /// Girişini yapmış müşaviri olmayan firmada bunları kapatabilecek kimse yoktur; yalnız belge süresi hatırlatılır.
    /// </summary>
    private const ReminderCategories NeedsAdvisor = ReminderCategories.MonthClosing | ReminderCategories.MissingDocuments;

    internal async Task<List<PlannedReminder>> PlanAsync(
        IReadOnlyList<CompanyFacts> companies, DateOnly today, CancellationToken cancellationToken)
    {
        if (companies.Count == 0)
        {
            return [];
        }

        var history = await ReadHistoryAsync(companies, today, cancellationToken);
        var people = await ReadPeopleAsync(companies, cancellationToken);
        var toCompanies =
            from company in companies
            let advisors = people.FindAll(p => p.TenantId == company.Id && p.Role == AccessRole.Advisor && p.HasLoggedIn)
            let muted = advisors.Aggregate(
                advisors.Count == 0 ? NeedsAdvisor : ReminderCategories.None, (all, advisor) => all | advisor.Muted)
            from admin in people.Where(p => p.TenantId == company.Id && p.Role == AccessRole.CompanyAdmin && p.HasLoggedIn)
            let due = FindForCompany(company, admin, ~muted, history)
            where due.Any
            select ToCompany(admin, due, [.. advisors.Select(a => a.Name)]);
        var toAdvisors =
            from advisor in people.Where(p => p.Role == AccessRole.Advisor && p.HasLoggedIn)
            group advisor by (advisor.UserId, advisor.Email, advisor.Name) into person
            let due = FindForAdvisor([.. person], companies, history)
            where due.Count > 0
            select ToAdvisor(person.Key.UserId, person.Key.Email, person.Key.Name, due);
        return [.. toCompanies, .. toAdvisors];
    }

    private static Due FindForCompany(CompanyFacts company, Person admin, ReminderCategories allowed, History history)
    {
        if (history.HasToday(admin))
        {
            return Due.Nothing(company);
        }

        var work = company.Work;
        var firstOfMonth = TimesheetMonth.Of(history.Today).First;

        // Elle giden e-posta aynı işleri yazar; haftayı o da yeniden başlatır.
        DateOnly? LastOf(ReminderCategories category) => Later(history.LastOf(admin, category)?.Day, company.LastManualEmailTo(admin.GrantedAtUtc));

        bool AreMonthsDue(DateOnly? last) => ReminderSchedule.IsDue(
            last, history.Today, hasNewWork: last < firstOfMonth && work.Months[^1].Month == firstOfMonth.AddMonths(-1));

        return new Due(company)
        {
            Months = allowed.HasFlag(ReminderCategories.MonthClosing) && work.Months.Count > 0
                && AreMonthsDue(LastOf(ReminderCategories.MonthClosing)) ? work.Months : [],
            Missing = allowed.HasFlag(ReminderCategories.MissingDocuments)
                && ReminderSchedule.IsDue(LastOf(ReminderCategories.MissingDocuments), history.Today, hasNewWork: false) ? work.Missing : [],
            Documents = FindDocuments(company, admin, allowed, history),
        };
    }

    /// <summary>
    /// Müşavirin haftası firma başına değil kendi başınadır: günü gelince bütün firmalarında bekleyen her şey tek iletide yazılır.
    /// Ayrı sayılsaydı, firmaları ayrı günlerde kapanan müşavire neredeyse her gün ileti giderdi. Yalnız yeni kapanan ay beklemez.
    /// </summary>
    /// <remarks>Belgenin iki basamağının arası haftadan uzundur; bu yüzden özet hiçbir basamağı atlamaz.</remarks>
    private static List<Due> FindForAdvisor(IReadOnlyList<Person> accesses, IReadOnlyList<CompanyFacts> companies, History history)
    {
        var work = accesses.Select(a => (Access: a, Company: companies.Single(c => c.Id == a.TenantId))).ToList();
        var last = history.LastDayOfAdvisor(accesses[0].UserId);
        if (last == history.Today || !ReminderSchedule.IsDue(
            last, history.Today, hasNewWork: work.Exists(w => HasNewClosing(w.Company, w.Access, history))))
        {
            return [];
        }

        return
        [
            .. from item in work
               let due = new Due(item.Company)
               {
                   Payrolls = AwaitsPayroll(item.Company, item.Access)
                       ? [.. item.Company.Work.Payrolls.Where(p => p.CanBeCalculated).Select(p => p.Month)] : [],
                   Documents = FindDocuments(item.Company, item.Access, ~item.Access.Muted, history),
               }
               where due.Any
               select due,
        ];
    }

    private static bool AwaitsPayroll(CompanyFacts company, Person advisor) =>
        company.Work.LastClosingUtc is not null && !advisor.Muted.HasFlag(ReminderCategories.PayrollApproval);

    /// <summary>Müşavirin daha haberini almadığı bir kapanış var mı?</summary>
    private static bool HasNewClosing(CompanyFacts company, Person advisor, History history) =>
        AwaitsPayroll(company, advisor)
        && !(company.Work.LastClosingUtc <= history.LastOf(advisor, ReminderCategories.PayrollApproval)?.AtUtc);

    private static IReadOnlyList<DueDocument> FindDocuments(
        CompanyFacts company, Person person, ReminderCategories allowed, History history) =>
        !allowed.HasFlag(ReminderCategories.DocumentExpiry)
            ? []
            : [.. company.Expiring
                .Select(d => new DueDocument(d, ExpirySchedule.StageOn(d.ExpiresOn, history.Today)))
                .Where(d => !history.IsTold(person, d))
                .OrderBy(d => d.Document.ExpiresOn).ThenBy(d => d.Document.EmployeeId).ThenBy(d => d.Document.DocumentId)];

    private PlannedReminder ToCompany(Person admin, Due due, IReadOnlyList<string> advisors)
    {
        static PendingDocument ToPending(DueDocument due) =>
            new(due.Document.EmployeeId, due.Document.EmployeeName, due.Document.TypeCode, due.Document.ExpiresOn);

        var work = new PendingWork(due.Months, [.. due.Documents.Where(d => d.IsExpired).Select(ToPending)], due.Missing, [])
        {
            Approaching = [.. due.Documents.Where(d => !d.IsExpired).Select(ToPending)],
        };
        var text = new ReminderText(
            work, due.Company.Name, new ReminderSignature(advisors, IsAutomatic: true), CompanyPage.AddressOf(configuration, due.Company.Id));
        return new PlannedReminder(
            admin.UserId, AccessRole.CompanyAdmin, [due], new EmailMessage(admin.Email, ReminderText.SubjectOf(due.Company.Name), text.Full));
    }

    private PlannedReminder ToAdvisor(string userId, string address, string name, IReadOnlyList<Due> companies)
    {
        var documents = companies.SelectMany(c => c.Documents).ToList();
        var expired = documents.Count(d => d.IsExpired);
        return new PlannedReminder(userId, AccessRole.Advisor, companies, AdvisorReminderEmail.Compose(
            address,
            name,
            [.. companies.Where(c => c.Payrolls.Count > 0).Select(c => new PayrollsToApprove(c.Company.Name, c.Payrolls))],
            documents.Count == 0
                ? null
                : new DocumentCounts(documents.Count - expired, expired, companies.Count(c => c.Documents.Count > 0)),
            configuration["App:BaseUrl"]!));
    }

    private static DateOnly? Later(DateOnly? one, DateOnly? other) => one is null || other > one ? other : one;

    /// <remarks>Firmalar okunduktan sonra sorulur: okuma sürerken erişimi kapatılan kişiye gönderilmez.</remarks>
    private async Task<List<Person>> ReadPeopleAsync(IReadOnlyList<CompanyFacts> companies, CancellationToken cancellationToken)
    {
        var companyIds = companies.Select(c => c.Id).ToList();
        var accesses = await platform.TenantAccesses
            .Where(a => a.RevokedAtUtc == null && a.Role != AccessRole.Employee && companyIds.Contains(a.TenantId))
            .Join(platform.Users, a => a.UserId, u => u.Id, (a, u) => new
            {
                a.TenantId, a.Role, a.GrantedAtUtc, u.Id, Email = u.Email!, u.DisplayName, HasLoggedIn = u.PasswordHash != null,
            })
            .OrderBy(a => a.TenantId).ThenBy(a => a.DisplayName).ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);
        var advisorIds = accesses.Where(a => a.Role == AccessRole.Advisor).Select(a => a.Id).Distinct().ToList();
        var muted = (await platform.MutedReminders.AsNoTracking().Where(m => advisorIds.Contains(m.UserId)).ToListAsync(cancellationToken))
            .ToLookup(m => m.UserId);

        return accesses.ConvertAll(a => new Person(
            a.Id, a.TenantId, a.Role, a.GrantedAtUtc, a.Email, a.DisplayName, a.HasLoggedIn,
            a.Role != AccessRole.Advisor
                ? ReminderCategories.None
                : muted[a.Id].Where(m => m.TenantId is null || m.TenantId == a.TenantId)
                    .Aggregate(ReminderCategories.None, (all, m) => all | m.Category)));
    }

    private async Task<History> ReadHistoryAsync(IReadOnlyList<CompanyFacts> companies, DateOnly today, CancellationToken cancellationToken)
    {
        var companyIds = companies.Select(c => c.Id).ToList();
        var recent = today.AddDays(-ReminderSchedule.RepeatDays);
        var reminders = await platform.SentReminders.AsNoTracking()
            .Where(r => (r.Role == AccessRole.Advisor || companyIds.Contains(r.TenantId)) && r.SentOn >= recent && r.SentOn <= today && r.Outcome != EmailOutcome.Failed)
            .ToListAsync(cancellationToken);

        var oldest = companies.SelectMany(c => c.Expiring).Select(d => (DateOnly?)d.ExpiresOn).Min();
        var documents = await platform.SentExpiryReminders.AsNoTracking()
            .Where(r => companyIds.Contains(r.TenantId) && r.ExpiresOn >= oldest)
            .Select(r => new { r.UserId, r.TenantId, r.DocumentId, r.ExpiresOn, r.Stage })
            .ToListAsync(cancellationToken);
        return new History(
            today,
            reminders.ToLookup(r => (r.UserId, r.TenantId)),
            documents.ToLookup(r => (r.UserId, r.TenantId, r.DocumentId, r.ExpiresOn), r => r.Stage));
    }

    /// <summary>Firmaya erişimi açık bir yetkili ya da müşavir. Çalışan yoktur: hatırlatma bütün personeli anlatır.</summary>
    private sealed record Person(
        string UserId, int TenantId, AccessRole Role, DateTime GrantedAtUtc, string Email, string Name, bool HasLoggedIn,
        ReminderCategories Muted);

    /// <summary>Kime neyin gittiği. Kesin gitmeyen ileti gitmemiş sayılır.</summary>
    private sealed record History(
        DateOnly Today,
        ILookup<(string UserId, int TenantId), SentReminder> Reminders,
        ILookup<(string UserId, int TenantId, int DocumentId, DateOnly ExpiresOn), int> Documents)
    {
        public bool HasToday(Person person) => Reminders[(person.UserId, person.TenantId)].Any(r => r.SentOn == Today);

        /// <summary>Müşavirin haftası kişiye bağlıdır: son iletinin anlattığı firma bugün okunamasa da hafta sürer.</summary>
        public DateOnly? LastDayOfAdvisor(string userId) => Reminders.Where(g => g.Key.UserId == userId).SelectMany(g => g)
            .Where(r => r.Role == AccessRole.Advisor).Max(r => (DateOnly?)r.SentOn);

        public (DateOnly Day, DateTime AtUtc)? LastOf(Person person, ReminderCategories category) =>
            Reminders[(person.UserId, person.TenantId)].Where(r => r.Categories.HasFlag(category)).MaxBy(r => r.SentOn) is { } last
                ? (last.SentOn, last.SentAtUtc)
                : null;

        /// <summary>Takvim sonradan değişirse, daha geç basamakta haber alan kişiye erken basamak yeniden gitmez.</summary>
        public bool IsTold(Person person, DueDocument due) =>
            Documents[(person.UserId, person.TenantId, due.Document.DocumentId, due.Document.ExpiresOn)].Any(stage => stage <= due.Stage);
    }
}

/// <summary>Açılıp okunmuş bir firmanın bugünkü hali.</summary>
/// <param name="Expiring">Süresi yaklaşan ve geçen bütün belgeler.</param>
/// <param name="LastManualEmailUtc">Müşavirin elle son e-posta hatırlatması. WhatsApp'ın gidip gitmediği bilinmez, sayılmaz.</param>
internal sealed record CompanyFacts(
    int Id, string Name, PendingWork Work, IReadOnlyList<ExpiringDocument> Expiring, DateTime? LastManualEmailUtc)
{
    /// <summary>Elle son e-postanın, erişimi <paramref name="grantedAtUtc"/> anında açılan yetkiliye gittiği gün. Sonradan eklenen onu almamıştır.</summary>
    public DateOnly? LastManualEmailTo(DateTime grantedAtUtc) =>
        LastManualEmailUtc is { } sent && sent > grantedAtUtc ? sent.DayInTurkey() : null;
}

internal sealed record DueDocument(ExpiringDocument Document, int Stage)
{
    public bool IsExpired => Stage < 0;
}

/// <summary>Bir kişiye bir firma için bugün hatırlatılacaklar.</summary>
internal sealed record Due(CompanyFacts Company)
{
    public IReadOnlyList<AwaitedMonth> Months { get; init; } = [];

    public IReadOnlyList<PendingDocument> Missing { get; init; } = [];

    public IReadOnlyList<DueDocument> Documents { get; init; } = [];

    public IReadOnlyList<DateOnly> Payrolls { get; init; } = [];

    public bool Any => Categories != ReminderCategories.None;

    public ReminderCategories Categories =>
        (Months.Count > 0 ? ReminderCategories.MonthClosing : 0)
        | (Missing.Count > 0 ? ReminderCategories.MissingDocuments : 0)
        | (Documents.Count > 0 ? ReminderCategories.DocumentExpiry : 0)
        | (Payrolls.Count > 0 ? ReminderCategories.PayrollApproval : 0);

    public static Due Nothing(CompanyFacts company) => new(company);
}

/// <param name="Companies">İletinin anlattığı firmalar; yetkiliye gidende tektir.</param>
internal sealed record PlannedReminder(string UserId, AccessRole Role, IReadOnlyList<Due> Companies, EmailMessage Message)
{
    public override string ToString() => $"{nameof(PlannedReminder)} {UserId}";
}
