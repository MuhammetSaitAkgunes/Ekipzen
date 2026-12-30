using System.Runtime.InteropServices;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Expiry;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Reminders;
using Ekipzen.Infrastructure.Email;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Notifications;

/// <summary>
/// Kimsenin onayını beklemeden giden hatırlatmalar. Kime neyin gittiği platform veritabanında durur (<see cref="SentReminder"/>,
/// <see cref="SentExpiryReminder"/>). Bu yüzden istek ne zaman ve kaç kez gelirse gelsin yalnız eksik kalanlar gider.
/// </summary>
public sealed class AutomaticReminderSender(
    PlatformDbContext platform,
    TenantScopeFactory tenants,
    ReminderPlanner planner,
    ReminderMailer mailer,
    TimeProvider clock,
    ILogger<AutomaticReminderSender> logger) : IAutomaticReminderSender
{
    /// <summary>Yanıt vermeyen e-posta sunucusu öteki kişileri bekletmesin.</summary>
    private static readonly TimeSpan LimitPerEmail = TimeSpan.FromMinutes(1);

    public async Task<SendAutomaticRemindersResult> SendAsync(DateOnly? today, CancellationToken cancellationToken)
    {
        await using var single = await AppLock.AcquireAsync(
            platform.Database.GetConnectionString()!,
            "Ekipzen.ExpiryReminders",
            "Hatırlatmalar şu an gönderiliyor. Biraz sonra yeniden deneyin.",
            cancellationToken);

        var day = ReminderDay.Of(today, clock);
        var readings = await ReadCompaniesAsync(day.Date, cancellationToken);
        var reminders = await planner.PlanAsync([.. readings.Select(r => r.Facts).OfType<CompanyFacts>()], day.Date, cancellationToken);

        // Sıra her istekte değişir: yavaş ve hatalı bir adres hep başta kalsaydı, o sırada bırakılan her istek aynı kişide
        // biter, ötekilere hiç sıra gelmezdi.
        Random.Shared.Shuffle(CollectionsMarshal.AsSpan(reminders));

        var outcomes = new List<EmailOutcome>(reminders.Count);
        foreach (var reminder in reminders)
        {
            // İstek bırakılırsa yeni kişiye başlanmaz, başlanmış olan yarıda kesilmez.
            cancellationToken.ThrowIfCancellationRequested();
            outcomes.Add(await DeliverAsync(reminder, day));
        }

        return Summarize(outcomes, readings);
    }

    private SendAutomaticRemindersResult Summarize(List<EmailOutcome> outcomes, List<CompanyReading> readings)
    {
        int CountOf(EmailOutcome outcome) => outcomes.Count(o => o == outcome);

        var result = new SendAutomaticRemindersResult(
            Completed: CountOf(EmailOutcome.Failed) == 0 && readings.All(r => r.Company.Outcome != ReminderOutcome.Failed),
            CountOf(EmailOutcome.Sent), CountOf(EmailOutcome.Failed), CountOf(EmailOutcome.Unknown),
            readings.ConvertAll(r => r.Company));
        logger.LogInformation(
            "Hatırlatmalar bitti. Gönderilen={Sent} Gönderilemeyen={Failed} Bilinmeyen={Unknown} Tamamlandı={Completed}",
            result.EmailsSent, result.EmailsFailed, result.EmailsUnknown, result.Completed);
        return result;
    }

    private async Task<List<CompanyReading>> ReadCompaniesAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var companies = await platform.Tenants.AsNoTracking().OrderBy(t => t.Id).ToListAsync(cancellationToken);
        var readings = new List<CompanyReading>(companies.Count);
        foreach (var company in companies)
        {
            readings.Add(await ReadCompanyAsync(company, today, cancellationToken));
        }

        return readings;
    }

    private async Task<CompanyReading> ReadCompanyAsync(Tenant company, DateOnly today, CancellationToken cancellationToken)
    {
        if (company.Status != TenantStatus.Active)
        {
            return CompanyReading.Unread(company, ReminderOutcome.Skipped, $"Firma açık değil, durumu {company.Status}.");
        }

        try
        {
            await using var scope = await tenants.OpenAsync(company.Id, cancellationToken);
            var facts = await ReadFactsAsync(scope.ServiceProvider, company, today, cancellationToken);
            return new CompanyReading(new ReminderCompanyDto(company.Id, company.Name, ReminderOutcome.Checked, Reason: null), facts);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Hangi hata olursa olsun öteki firmalara bakılır.
            logger.LogError(ex, "Firmanın bekleyen işleri okunamadı, ötekilerle sürülüyor. Firma={TenantId}", company.Id);
            return CompanyReading.Unread(
                company,
                ReminderOutcome.Failed,
                ex is TenantUnavailableException ? ex.Message : "Okunamadı. Ayrıntısı günlükte.");
        }
    }

    private static async Task<CompanyFacts> ReadFactsAsync(
        IServiceProvider services, Tenant company, DateOnly today, CancellationToken cancellationToken)
    {
        // Yalnız e-posta: kesin gitmeyenlerin dışında alıcısı kalmayan hatırlatma firmaya ulaşmamıştır.
        var lastManual = await services.GetRequiredService<TenantDbContext>().Set<CompanyReminder>()
            .Where(r => r.Recipients > r.EmailsFailed)
            .MaxAsync(r => (DateTime?)r.RemindedAtUtc, cancellationToken);
        return new CompanyFacts(
            company.Id,
            company.Name,
            await services.GetRequiredService<ICompanyStatusReader>().ReadPendingAsync(today, cancellationToken),
            await services.GetRequiredService<IExpiringDocuments>()
                .ListAsync(today.AddDays(ExpirySchedule.WarningDays), cancellationToken),
            lastManual);
    }

    /// <remarks>
    /// Kayıt gönderimden önce kesinleşir: kayda geçemeyecek ileti hiç gitmez, uygulama arada ölürse ileti ikinci kez gitmez.
    /// Yalnız gitmediği kesin olan ileti sıradaki istekte yeniden denenir.
    /// </remarks>
    private async Task<EmailOutcome> DeliverAsync(PlannedReminder reminder, ReminderDay day)
    {
        var outcome = EmailOutcome.Failed;
        try
        {
            if (!await IsStillOpenAsync(reminder))
            {
                return outcome;
            }

            var documents = ToRecords(reminder, day);
            var records = await RecordAsync(reminder, documents, day);

            // Kayıt artık açık: sonucu yazılamazsa ileti gitse de gitmese de yinelenmez, yanıt da onu bilinmiyor sayar.
            outcome = EmailOutcome.Unknown;

            using var limit = new CancellationTokenSource(LimitPerEmail);
            var result = await mailer.SendAsync(reminder.UserId, reminder.Message, limit.Token);

            records.ForEach(r => r.Finish(result));
            if (result == EmailOutcome.Failed)
            {
                platform.RemoveRange(documents);
            }

            await platform.SaveChangesAsync();
            return result;
        }
        catch (Exception ex)
        {
            // Hatanın yalnız türü ve SQL numarası yazılır: SQL'in mesajı satırdaki değeri taşıyabilir.
            logger.LogError(
                "Hatırlatmanın kaydı yazılamadı, ötekilerle sürülüyor. Kişi={UserId} Hata={ErrorType} Sql={SqlError}",
                reminder.UserId, ex.GetType().Name, SqlErrors.NumberOf(ex));
            return outcome;
        }
        finally
        {
            // Yazılamayan kayıt, sıradaki kişininkiyle birlikte yazılmasın.
            platform.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Gönderim uzun sürebilir ve ileti ad taşır: erişimi o arada kapatılana gitmez. Müşavirin firmalarından biri bile kapandıysa
    /// metin eskimiştir; sıradaki istekte yenisi kurulur.
    /// </summary>
    private async Task<bool> IsStillOpenAsync(PlannedReminder reminder)
    {
        var companyIds = reminder.Companies.Select(c => c.Company.Id).ToList();
        return await platform.TenantAccesses.CountAsync(a =>
            a.UserId == reminder.UserId && a.Role == reminder.Role && a.RevokedAtUtc == null && companyIds.Contains(a.TenantId))
            == companyIds.Count;
    }

    private static List<SentExpiryReminder> ToRecords(PlannedReminder reminder, ReminderDay day) =>
    [
        .. from company in reminder.Companies
           from due in company.Documents
           select new SentExpiryReminder
           {
               UserId = reminder.UserId,
               TenantId = company.Company.Id,
               DocumentId = due.Document.DocumentId,
               ExpiresOn = due.Document.ExpiresOn,
               Stage = due.Stage,
               SentAtUtc = day.NowUtc,
           },
    ];

    private async Task<List<SentReminder>> RecordAsync(PlannedReminder reminder, List<SentExpiryReminder> documents, ReminderDay day)
    {
        // Bugün gitmediği kesinleşmiş iletinin satırı durur; yenisi onun üstüne yazılır.
        var companyIds = reminder.Companies.Select(c => c.Company.Id).ToList();
        var earlier = await platform.SentReminders
            .Where(r => r.UserId == reminder.UserId && r.SentOn == day.Date && companyIds.Contains(r.TenantId))
            .ToDictionaryAsync(r => r.TenantId);

        var records = new List<SentReminder>(reminder.Companies.Count);
        foreach (var company in reminder.Companies)
        {
            var record = earlier.GetValueOrDefault(company.Company.Id) ?? platform.Add(new SentReminder
            {
                UserId = reminder.UserId, TenantId = company.Company.Id, Role = reminder.Role, SentOn = day.Date,
            }).Entity;
            record.Start(company.Categories, day.NowUtc);
            records.Add(record);
        }

        platform.AddRange(documents);
        await platform.SaveChangesAsync();
        return records;
    }

    /// <summary>
    /// İsteğin günü. Yerelde ileri alınmışsa kaydın saati de o kadar ileridedir. Fark başta bir kez ölçülür: gece yarısını aşan
    /// istekte saat geri gitmez.
    /// </summary>
    private sealed record ReminderDay(DateOnly Date, int DaysAhead, TimeProvider Clock)
    {
        public DateTime NowUtc => Clock.GetUtcNow().UtcDateTime.AddDays(DaysAhead);

        public static ReminderDay Of(DateOnly? chosen, TimeProvider clock)
        {
            var today = clock.TodayInTurkey();
            var date = chosen ?? today;
            return new ReminderDay(date, date.DayNumber - today.DayNumber, clock);
        }
    }

    /// <param name="Facts">Okunamayan ya da açık olmayan firmada boş.</param>
    private sealed record CompanyReading(ReminderCompanyDto Company, CompanyFacts? Facts)
    {
        public static CompanyReading Unread(Tenant company, ReminderOutcome outcome, string reason) =>
            new(new ReminderCompanyDto(company.Id, company.Name, outcome, reason), Facts: null);
    }
}
