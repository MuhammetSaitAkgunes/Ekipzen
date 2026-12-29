using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Reminders;

public sealed class AutomaticReminders(PlatformDbContext platform) : IAutomaticReminders
{
    public async Task<ReminderChoices> ReadChoicesAsync(
        string userId, IReadOnlyCollection<int> companyIds, CancellationToken cancellationToken)
    {
        var own = await platform.MutedReminders.AsNoTracking().Where(m => m.UserId == userId)
            .OrderBy(m => m.Category).Select(m => new { m.TenantId, m.Category }).ToListAsync(cancellationToken);
        var others = await (
            from access in platform.TenantAccesses
            where access.RevokedAtUtc == null && access.Role == AccessRole.Advisor && access.UserId != userId
                && companyIds.Contains(access.TenantId)
            join muted in platform.MutedReminders on access.UserId equals muted.UserId
            where (muted.TenantId == null || muted.TenantId == access.TenantId) && muted.Category != ReminderCategories.PayrollApproval
            join advisor in platform.Users on access.UserId equals advisor.Id
            select new { access.TenantId, muted.Category, advisor.DisplayName }).Distinct().ToListAsync(cancellationToken);

        var reachable = await platform.TenantAccesses
            .Where(a => a.RevokedAtUtc == null && a.Role == AccessRole.CompanyAdmin && companyIds.Contains(a.TenantId))
            .Join(platform.Users.Where(u => u.PasswordHash != null), a => a.UserId, u => u.Id, (a, _) => a.TenantId)
            .ToHashSetAsync(cancellationToken);

        return new ReminderChoices(
            [.. own.Where(m => m.TenantId is null).Select(m => m.Category)],
            own.Where(m => m.TenantId is not null).ToLookup(m => m.TenantId!.Value, m => m.Category),
            others.OrderBy(m => m.Category).ThenBy(m => m.DisplayName, StringComparer.Ordinal)
                .ToLookup(m => m.TenantId, m => new MutedByOtherDto(m.Category, m.DisplayName)),
            reachable);
    }

    public async Task ChooseAsync(string userId, int? companyId, ReminderCategories category, bool isOn, CancellationToken cancellationToken)
    {
        var muted = platform.MutedReminders.Where(m => m.UserId == userId && m.TenantId == companyId && m.Category == category);
        if (isOn)
        {
            await muted.ExecuteDeleteAsync(cancellationToken);
            return;
        }

        if (await muted.AnyAsync(cancellationToken))
        {
            return;
        }

        platform.Add(new MutedReminder { UserId = userId, TenantId = companyId, Category = category });
        try
        {
            await platform.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            // Öteki sekme aynı anda kapattı; istenen hal zaten bu.
        }
    }

    public async Task<IReadOnlyList<AutomaticReminder>> ListAsync(
        string userId, IReadOnlyCollection<int> companyIds, DateOnly since, CancellationToken cancellationToken)
    {
        var sent = await platform.SentReminders.AsNoTracking()
            .Where(r => companyIds.Contains(r.TenantId) && r.SentOn >= since
                && (r.Role == AccessRole.CompanyAdmin || r.UserId == userId))
            .ToListAsync(cancellationToken);
        return
        [
            .. from reminder in sent
               group reminder by (reminder.TenantId, reminder.SentOn, reminder.Role) into sameDay
               select new AutomaticReminder(
                   sameDay.Key.TenantId,
                   IsToCompany: sameDay.Key.Role == AccessRole.CompanyAdmin,
                   sameDay.Aggregate(ReminderCategories.None, (all, r) => all | r.Categories).Split(),
                   sameDay.ToList().ToDto()),
        ];
    }
}
