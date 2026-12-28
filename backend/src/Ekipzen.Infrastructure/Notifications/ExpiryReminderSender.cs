using System.Runtime.InteropServices;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Expiry;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Notifications;

/// <summary>
/// Kime neyin bildirildiği platform veritabanında durur (<see cref="SentExpiryReminder"/>). Bu yüzden istek ne zaman ve
/// kaç kez gelirse gelsin yalnız eksik kalanlar gider: yarıda kesilen, okunamayan firma ya da gitmeyen ileti sıradaki
/// istekte tamamlanır.
/// </summary>
public sealed class ExpiryReminderSender(
    PlatformDbContext platform,
    TenantScopeFactory tenants,
    IEmailSender email,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<ExpiryReminderSender> logger) : IExpiryReminderSender
{
    /// <summary>Yanıt vermeyen e-posta sunucusu öteki kişileri bekletmesin.</summary>
    private static readonly TimeSpan LimitPerEmail = TimeSpan.FromMinutes(1);

    public async Task<SendExpiryRemindersResult> SendAsync(CancellationToken cancellationToken)
    {
        await using var single = await AppLock.AcquireAsync(
            platform.Database.GetConnectionString()!,
            "Ekipzen.ExpiryReminders",
            "Süre bildirimi şu an gönderiliyor. Biraz sonra yeniden deneyin.",
            cancellationToken);

        var today = clock.TodayInTurkey();
        var readings = await ReadCompaniesAsync(today, cancellationToken);
        var reminders = await FindUnsentAsync([.. readings.SelectMany(r => r.Due)], cancellationToken);

        // Sıra her istekte değişir: yavaş ve hatalı bir adres hep başta kalsaydı, o sırada bırakılan her istek aynı kişide
        // biter, ötekilere hiç sıra gelmezdi.
        Random.Shared.Shuffle(CollectionsMarshal.AsSpan(reminders));

        var failed = 0;
        foreach (var reminder in reminders)
        {
            // İstek bırakılırsa yeni kişiye başlanmaz, başlanmış olan yarıda kesilmez.
            cancellationToken.ThrowIfCancellationRequested();
            failed += await TrySendAsync(reminder) ? 0 : 1;
        }

        var completed = failed == 0 && readings.All(r => r.Company.Outcome != ReminderOutcome.Failed);
        logger.LogInformation(
            "Süre bildirimi bitti. Gönderilen={Sent} Gönderilemeyen={Failed} Tamamlandı={Completed}",
            reminders.Count - failed,
            failed,
            completed);
        return new SendExpiryRemindersResult(
            completed, reminders.Count - failed, failed, [.. readings.Select(r => r.Company)]);
    }

    private async Task<List<CompanyDue>> ReadCompaniesAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var companies = await platform.Tenants.AsNoTracking().OrderBy(t => t.Id).ToListAsync(cancellationToken);
        var readings = new List<CompanyDue>(companies.Count);
        foreach (var company in companies)
        {
            readings.Add(await ReadCompanyAsync(company, today, cancellationToken));
        }

        return readings;
    }

    private async Task<CompanyDue> ReadCompanyAsync(Tenant company, DateOnly today, CancellationToken cancellationToken)
    {
        if (company.Status != TenantStatus.Active)
        {
            return CompanyDue.Unread(company, ReminderOutcome.Skipped, $"Firma açık değil, durumu {company.Status}.");
        }

        try
        {
            await using var scope = await tenants.OpenAsync(company.Id, cancellationToken);
            var documents = await scope.ServiceProvider.GetRequiredService<IExpiringDocuments>()
                .ListAsync(today.AddDays(ExpirySchedule.WarningDays), cancellationToken);
            return new CompanyDue(
                new ReminderCompanyDto(company.Id, company.Name, ReminderOutcome.Checked, Reason: null),
                [.. documents.Select(d => new DueDocument(
                    company.Id, d.DocumentId, d.ExpiresOn, ExpirySchedule.StageOn(d.ExpiresOn, today)))]);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Hangi hata olursa olsun öteki firmalara bakılır.
            logger.LogError(ex, "Firmanın belge süreleri okunamadı, ötekilerle sürülüyor. Firma={TenantId}", company.Id);
            return CompanyDue.Unread(
                company,
                ReminderOutcome.Failed,
                ex is TenantUnavailableException ? ex.Message : "Okunamadı. Ayrıntısı günlükte.");
        }
    }

    /// <remarks>
    /// Alıcılar firmalar okunduktan sonra sorulur: okuma sürerken erişimi kapatılan kişiye gönderilmez.
    /// Davetini kabul etmemiş kişi henüz giremez; kabul edince sıradaki istekte haber alır. Çalışana gitmez: sayı bütün
    /// personelin belgelerini anlatır.
    /// </remarks>
    private async Task<List<PersonReminder>> FindUnsentAsync(
        IReadOnlyList<DueDocument> due, CancellationToken cancellationToken)
    {
        if (due.Count == 0)
        {
            return [];
        }

        var companyIds = due.Select(d => d.TenantId).Distinct().ToList();
        var oldest = due.Min(d => d.ExpiresOn);
        var sent = (await platform.SentExpiryReminders.AsNoTracking()
                .Where(r => companyIds.Contains(r.TenantId) && r.ExpiresOn >= oldest)
                .Select(r => new { r.UserId, r.TenantId, r.DocumentId, r.ExpiresOn, r.Stage })
                .ToListAsync(cancellationToken))
            .ToLookup(r => (r.UserId, r.TenantId, r.DocumentId, r.ExpiresOn), r => r.Stage);
        var roles = AccessArea.Company.Roles();
        var recipients = await platform.TenantAccesses
            .Where(a => a.RevokedAtUtc == null && roles.Contains(a.Role) && companyIds.Contains(a.TenantId))
            .Join(
                platform.Users.Where(u => u.PasswordHash != null),
                a => a.UserId,
                u => u.Id,
                (a, u) => new { a.TenantId, Person = new Recipient(u.Id, u.Email!, u.DisplayName) })
            .ToListAsync(cancellationToken);

        var dueByCompany = due.ToLookup(d => d.TenantId);
        return [.. recipients
            .GroupBy(r => r.Person, r => r.TenantId)
            .Select(person => new PersonReminder(person.Key, [.. person
                .SelectMany(companyId => dueByCompany[companyId])
                .Where(d => !sent[(person.Key.UserId, d.TenantId, d.DocumentId, d.ExpiresOn)]
                    .Any(stage => stage <= d.Stage))]))
            .Where(reminder => reminder.Documents.Count > 0)];
    }

    /// <remarks>
    /// Kayıt gönderimden önce yazılır, sonra onaylanır: kayda geçemeyecek ileti hiç gitmez, gitmeyen ileti de kayda
    /// geçmez. Uygulama tam gönderimle onay arasında ölürse ileti sıradaki istekte yinelenir; son tarihi
    /// kaçırmaktansa bu yeğlenir.
    /// </remarks>
    private async Task<bool> TrySendAsync(PersonReminder reminder)
    {
        try
        {
            await using var transaction = await platform.Database.BeginTransactionAsync();
            platform.AddRange(reminder.Documents.Select(d => new SentExpiryReminder
            {
                UserId = reminder.Person.UserId,
                TenantId = d.TenantId,
                DocumentId = d.DocumentId,
                ExpiresOn = d.ExpiresOn,
                Stage = d.Stage,
                SentAtUtc = clock.GetUtcNow().UtcDateTime,
            }));
            await platform.SaveChangesAsync();

            using var limit = new CancellationTokenSource(LimitPerEmail);
            await email.SendAsync(Compose(reminder), limit.Token);
            await transaction.CommitAsync();
            return true;
        }
        catch (Exception ex)
        {
            // Hatanın yalnız türü ve SQL numarası yazılır: e-posta sunucusunun mesajı alıcının adresini, SQL'inki satırdaki
            // değeri taşıyabilir.
            logger.LogError(
                "Süre bildirimi gönderilemedi, ötekilerle sürülüyor. Kişi={UserId} Hata={ErrorType} Sql={SqlError}",
                reminder.Person.UserId,
                ex.GetType().Name,
                SqlErrors.NumberOf(ex));
            return false;
        }
        finally
        {
            // Gitmeyen iletinin kaydı, sıradaki kişininkiyle birlikte yazılmasın.
            platform.ChangeTracker.Clear();
        }
    }

    private EmailMessage Compose(PersonReminder reminder)
    {
        var expired = reminder.Documents.Count(d => d.Stage < 0);
        return ExpiryReminderEmail.Compose(
            reminder.Person.Email,
            reminder.Person.Name,
            new ReminderCounts(
                Approaching: reminder.Documents.Count - expired,
                Expired: expired,
                Companies: reminder.Documents.Select(d => d.TenantId).Distinct().Count()),
            configuration["App:BaseUrl"]!);
    }

    private sealed record DueDocument(int TenantId, int DocumentId, DateOnly ExpiresOn, int Stage);

    private sealed record Recipient(string UserId, string Email, string Name);

    private sealed record PersonReminder(Recipient Person, IReadOnlyList<DueDocument> Documents);

    private sealed record CompanyDue(ReminderCompanyDto Company, IReadOnlyList<DueDocument> Due)
    {
        public static CompanyDue Unread(Tenant company, ReminderOutcome outcome, string reason) =>
            new(new ReminderCompanyDto(company.Id, company.Name, outcome, reason), []);
    }
}
