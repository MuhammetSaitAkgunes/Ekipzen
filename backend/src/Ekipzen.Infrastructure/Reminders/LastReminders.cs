using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Reminders;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Reminders;

/// <summary>Seçili firmaya en son yapılan hatırlatmalar. Elle yapılan firmanın, kendiliğinden giden platformun veritabanındadır.</summary>
public sealed class LastReminders(TenantDbContext db, PlatformDbContext platform, ICurrentTenant tenant)
{
    public async Task<LastReminderPair> ReadAsync(CancellationToken cancellationToken)
    {
        var manual = await db.Set<CompanyReminder>().AsNoTracking().OrderByDescending(r => r.Number).FirstOrDefaultAsync(cancellationToken);
        var tenantId = tenant.Id;
        var toCompany = platform.SentReminders.AsNoTracking().Where(r => r.TenantId == tenantId && r.Role == AccessRole.CompanyAdmin);
        var automatic = await toCompany.Where(r => r.SentOn == toCompany.Max(last => last.SentOn)).ToListAsync(cancellationToken);
        return new LastReminderPair(manual, automatic.Count == 0 ? null : automatic.ToDto());
    }
}

/// <param name="Manual">Elle yapılan.</param>
/// <param name="Automatic">Kendiliğinden giden.</param>
public sealed record LastReminderPair(CompanyReminder? Manual, ReminderDto? Automatic)
{
    public ReminderDto? Latest => Manual?.ToDto() is { } manual && !(Automatic?.RemindedAtUtc > manual.RemindedAtUtc) ? manual : Automatic;
}

internal static class ReminderRecords
{
    public static ReminderDto ToDto(this CompanyReminder reminder) => new(
        reminder.RemindedAtUtc, reminder.RemindedByName, reminder.Recipients, reminder.EmailsSent, reminder.EmailsFailed,
        reminder.HasWhatsApp);

    /// <summary>Firmanın yetkililerine aynı gün ayrı ayrı giden iletiler tek hatırlatmadır.</summary>
    public static ReminderDto ToDto(this IReadOnlyCollection<SentReminder> sameDay) => new(
        sameDay.Max(r => r.SentAtUtc), RemindedBy: null, sameDay.Count, sameDay.Count(r => r.Outcome == EmailOutcome.Sent),
        sameDay.Count(r => r.Outcome == EmailOutcome.Failed), HasWhatsApp: false);
}
