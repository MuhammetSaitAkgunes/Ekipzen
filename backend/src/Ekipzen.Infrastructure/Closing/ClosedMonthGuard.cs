using System.Globalization;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Ekipzen.Infrastructure.Closing;

/// <summary>
/// Kapalı ayı değiştirecek kaydı reddeder. <see cref="TenantDbContext"/> her kaydetmeden önce çağırır: ayı etkileyen bir
/// satırı yazan yol, bu denetimi unutamaz.
/// </summary>
/// <remarks>
/// Kural: tarihli kayıt (puantaj, izin) kapalı aya hiç yazılamaz. Bir günden sonrakine kadar süren kayıt (düzen, hesap
/// kuralı, ücret, sigorta durumu) kapalı bir ayda da geçerli olacaksa yazılamaz; kişininki, kişi o ayda donmuşsa. Kartın
/// tarihleri, kapalı ayda çalışılan günleri ve o aydaki giriş ile çıkışı değiştiremez. Yeni eklenen personel engellenmez: özlük kaydı kapanışı
/// beklemez, donmuş ayda olmadığı kapanış ekranında ve kişinin sayfasında yazar. Kartın tarihsiz çalışma şekli ve ayrılış
/// nedeni de engellenmez, donmuş ay eski haliyle kalır.
/// </remarks>
internal static class ClosedMonthGuard
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    /// <summary>Ayın hesabının okuduğu satırlar. Bunlara yazan her işlem kapanışı bekler.</summary>
    private static bool AffectsMonths(EntityEntry entry) =>
        entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
        && entry.Entity is Employee or PastEmployment or TimesheetEntry or LeaveRequest or WorkPattern or WorkPatternDay or IPayTerm;

    public static bool HasMonthChanges(this ChangeTracker changes) => changes.Entries().Any(AffectsMonths);

    /// <summary>Ay kilidi alındıktan sonra çağrılır; arada ay kapanamaz.</summary>
    /// <exception cref="ConflictException">Değişiklik kapalı bir ayı değiştirirdi.</exception>
    public static async Task EnsureMonthsOpenAsync(this TenantDbContext db, CancellationToken cancellationToken)
    {
        var changes = db.ChangeTracker.Entries().Where(AffectsMonths).ToList();
        var closed = await db.Set<MonthClosing>().Where(c => c.ReopenedAtUtc == null)
            .OrderBy(c => c.Month).Select(c => new ClosedPeriod(c.Id, c.Month)).ToListAsync(cancellationToken);
        if (closed.Count == 0)
        {
            return;
        }

        List<ClosedPeriod> affected =
        [
            .. DatedRanges(changes).SelectMany(range => closed.Where(c => c.Overlaps(range.First, range.Last))),
            .. await AffectedByTermsAsync(db, changes, closed, cancellationToken),
            .. await AffectedByCardsAsync(db, changes, closed, cancellationToken),
        ];
        if (affected.Count > 0)
        {
            throw Closed(affected);
        }
    }

    private static IEnumerable<(DateOnly First, DateOnly Last)> DatedRanges(IEnumerable<EntityEntry> changes) =>
        changes.Select(change => change.Entity switch
        {
            TimesheetEntry entry => (entry.StartDate, entry.EndDate),
            LeaveRequest leave => (leave.StartDate, leave.EndDate),
            _ => ((DateOnly, DateOnly)?)null,
        }).OfType<(DateOnly, DateOnly)>();

    /// <summary>Kişilerin donmuş olduğu, yürürlükteki kapanmış aylar. Birçok kişiye yazan işlem kimi atlayacağını önceden buradan bilir.</summary>
    /// <returns>Personel numarasına göre ayların ilk günleri.</returns>
    public static async Task<ILookup<int, DateOnly>> FrozenMonthsAsync(
        this TenantDbContext db, IReadOnlyCollection<int> employeeIds, CancellationToken cancellationToken) =>
        (await (
            from closing in db.Set<MonthClosing>()
            where closing.ReopenedAtUtc == null
            join person in db.Set<ClosedEmployee>() on closing.Id equals person.MonthClosingId
            where EF.Parameter(employeeIds).Contains(person.EmployeeId)
            orderby closing.Month
            select new { person.EmployeeId, closing.Month }).ToListAsync(cancellationToken))
        .ToLookup(p => p.EmployeeId, p => p.Month);

    /// <summary>Süren kayıt, aynı sahibin bir sonraki kaydına kadarki ayları değiştirir.</summary>
    private static async Task<List<ClosedPeriod>> AffectedByTermsAsync(
        TenantDbContext db, IEnumerable<EntityEntry> changes, List<ClosedPeriod> closed, CancellationToken cancellationToken)
    {
        var terms = changes.Where(c => !BelongsToNewEmployee(c)).Select(c => TermOf(c.Entity)).OfType<Term>()
            .Where(term => closed.Exists(c => c.Overlaps(term.From, DateOnly.MaxValue))).ToList();
        if (terms.Count == 0)
        {
            return [];
        }

        var starts = (await StartsAsync(db, terms, cancellationToken)).ToLookup(s => (s.Kind, s.EmployeeId), s => s.From);
        var reached = terms.ConvertAll(term => (term.EmployeeId, Months: ReachedBy(term, starts[(term.Kind, term.EmployeeId)], closed)));
        var frozen = await db.FrozenMonthsAsync([.. terms.Select(term => term.EmployeeId).OfType<int>().Distinct()], cancellationToken);
        return [.. reached.SelectMany(r => r.EmployeeId is { } id ? r.Months.Where(c => frozen[id].Contains(c.Month)) : r.Months)];
    }

    private static List<ClosedPeriod> ReachedBy(Term term, IEnumerable<DateOnly> starts, List<ClosedPeriod> closed)
    {
        var next = starts.Where(from => from > term.From).Order().Select(from => (DateOnly?)from).FirstOrDefault();
        return closed.FindAll(c => c.Overlaps(term.From, next?.AddDays(-1) ?? DateOnly.MaxValue));
    }

    /// <summary>Aynı sahiplerin aynı türden bütün kayıtları. Tür başına tek sorgudur.</summary>
    private static async Task<List<Term>> StartsAsync(TenantDbContext db, List<Term> terms, CancellationToken cancellationToken)
    {
        var starts = new List<Term>();
        foreach (var kind in terms.GroupBy(term => term.Kind))
        {
            var owners = kind.Select(term => term.EmployeeId).OfType<int>().Distinct().ToList();
            var company = kind.Any(term => term.EmployeeId is null);
            starts.AddRange(await (kind.Key switch
            {
                TermKind.WorkPattern => db.Set<WorkPattern>()
                    .Where(p => p.EmployeeId == null ? company : EF.Parameter(owners).Contains(p.EmployeeId.Value))
                    .Select(p => new Term(TermKind.WorkPattern, p.EmployeeId, p.EffectiveFrom)),
                TermKind.PayRule => db.Set<PayRule>()
                    .Where(r => r.EmployeeId == null ? company : EF.Parameter(owners).Contains(r.EmployeeId.Value))
                    .Select(r => new Term(TermKind.PayRule, r.EmployeeId, r.EffectiveFrom)),
                TermKind.Wage => db.Set<EmployeeWage>().Where(w => EF.Parameter(owners).Contains(w.EmployeeId))
                    .Select(w => new Term(TermKind.Wage, w.EmployeeId, w.EffectiveFrom)),
                _ => db.Set<EmployeePayrollStatus>().Where(s => EF.Parameter(owners).Contains(s.EmployeeId))
                    .Select(s => new Term(TermKind.PayrollStatus, s.EmployeeId, s.EffectiveFrom)),
            }).ToListAsync(cancellationToken));
        }

        return starts;
    }

    private static Term? TermOf(object entity) => entity switch
    {
        WorkPattern p => new(TermKind.WorkPattern, p.EmployeeId, p.EffectiveFrom),
        PayRule r => new(TermKind.PayRule, r.EmployeeId, r.EffectiveFrom),
        EmployeeWage w => new(TermKind.Wage, w.EmployeeId, w.EffectiveFrom),
        EmployeePayrollStatus s => new(TermKind.PayrollStatus, s.EmployeeId, s.EffectiveFrom),
        IPayTerm other => throw new InvalidOperationException($"{other.GetType().Name} kapalı aylara karşı denetlenmiyor."),
        _ => null,
    };

    /// <summary>Kaydıyla birlikte eklenen kişi donmuş ayda zaten yoktur.</summary>
    private static bool BelongsToNewEmployee(EntityEntry change) =>
        change.Entity is EmployeePayrollStatus { Employee: { } } or EmployeeWage { Employee: { } }
        && change.Reference(nameof(EmployeeWage.Employee)).TargetEntry?.State == EntityState.Added;

    /// <summary>Tarih düzeltmesi ya da yeniden işe alma, kapalı ayda çalışılan günleri, girişi ya da çıkışı değiştiriyor mu?</summary>
    private static async Task<List<ClosedPeriod>> AffectedByCardsAsync(
        TenantDbContext db, IEnumerable<EntityEntry> changes, List<ClosedPeriod> closed, CancellationToken cancellationToken)
    {
        var cards = changes.Where(c => c is { Entity: Employee, State: EntityState.Modified })
            .Select(card => (((Employee)card.Entity).Id, Before: WorkedBefore(card), After: WorkedAfter(db, (Employee)card.Entity)))
            .Select(card => (card.Id, card.Before, Changed: closed.FindAll(c => IsChanged(c, card.Before, card.After))))
            .Where(card => card.Changed.Count > 0).ToList();
        if (cards.Count == 0)
        {
            return [];
        }

        // Kapanıştan sonra eklenen kişi o ayda zaten yoktur; tarihini düzeltmek donmuş ayı değiştirmez.
        var frozen = await db.FrozenMonthsAsync([.. cards.Select(card => card.Id)], cancellationToken);
        return [.. cards.SelectMany(card => card.Changed.Where(c =>
            frozen[card.Id].Contains(c.Month) || !c.Days().Any(card.Before.Contains)))];
    }

    private static Worked WorkedBefore(EntityEntry card) => new(
        (DateOnly)card.OriginalValues[nameof(Employee.HireDate)]!,
        (DateOnly?)card.OriginalValues[nameof(Employee.TerminationDate)]);

    private static List<Worked> WorkedAfter(TenantDbContext db, Employee employee) =>
    [
        new(employee.HireDate, employee.TerminationDate),
        .. employee.PastEmployments.Where(p => db.Entry(p).State == EntityState.Added).Select(p => new Worked(p.HireDate, p.TerminationDate)),
    ];

    /// <summary>Ayın son günü ayrılan çalışılan günleri değiştirmez, ama çıkışı o aydadır; giriş ve son gün ayrıca karşılaştırılır.</summary>
    private static bool IsChanged(ClosedPeriod month, Worked before, List<Worked> after) => month.Days().Any(d =>
        before.Contains(d) != after.Exists(p => p.Contains(d))
        || (before.Start == d) != after.Exists(p => p.Start == d)
        || (before.End == d) != after.Exists(p => p.End == d));

    private static ConflictException Closed(IEnumerable<ClosedPeriod> affected)
    {
        var months = affected.Select(c => c.Month).Distinct().Order().Select(m => m.ToString("MMMM yyyy", Turkish)).ToList();
        return new ConflictException(
            $"{string.Join(", ", months)} kapatılmış. Bu değişiklik {(months.Count == 1 ? "o ayı" : "o ayları")} da değiştireceği için kaydedilmedi. "
            + "Gerekiyorsa önce ayın kapanışı geri açılmalı.",
            ErrorCodes.MonthClosed);
    }

    private sealed record ClosedPeriod(int Id, DateOnly Month)
    {
        private DateOnly Last => Month.AddMonths(1).AddDays(-1);

        public bool Overlaps(DateOnly first, DateOnly last) => first <= Last && last >= Month;

        public IEnumerable<DateOnly> Days() => Enumerable.Range(0, Last.Day).Select(Month.AddDays);
    }

    private enum TermKind
    {
        WorkPattern,
        PayRule,
        Wage,
        PayrollStatus,
    }

    /// <param name="EmployeeId">Boşsa firmanın kaydı.</param>
    /// <param name="From">Kaydın başladığı gün.</param>
    private sealed record Term(TermKind Kind, int? EmployeeId, DateOnly From);

    private sealed record Worked(DateOnly Start, DateOnly? End)
    {
        public bool Contains(DateOnly date) => date >= Start && (End is null || date <= End);
    }
}
