using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Domain.Documents;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Retention;

public sealed class RetentionSettings(
    TenantDbContext db, PlatformDbContext platform, RetentionSchedule schedule, ICurrentUser user, TimeProvider clock) : IRetentionSettings
{
    /// <summary>Bugün geçerli olan süre.</summary>
    public async Task<int> YearsAsync(CancellationToken cancellationToken) =>
        (await CurrentAsync(cancellationToken))?.Years ?? RetentionSetting.DefaultYears;

    public async Task<RetentionSettingDto> ReadAsync(CancellationToken cancellationToken)
    {
        var settings = await db.Set<RetentionSetting>().AsNoTracking().OrderByDescending(s => s.Id).ToListAsync(cancellationToken);
        var today = clock.TodayInTurkey();
        var minimums = DocumentCatalog.Categories.SelectMany(c => c.Types)
            .Select(type => (type.Code, Minimum: schedule.MinimumFor(type.Code, today)))
            .Where(row => row.Minimum is not null)
            .GroupBy(row => row.Minimum!, row => row.Code)
            .OrderBy(group => group.Key.Years);
        return new RetentionSettingDto(
            settings.FirstOrDefault()?.Years ?? RetentionSetting.DefaultYears,
            settings.FirstOrDefault()?.Id,
            settings.ConvertAll(s => new RetentionChangeDto(s.Years, s.SetAtUtc, s.SetByName)),
            [.. minimums.Select(group => new RetentionMinimumDto(
                group.Key.Years, group.Key.Start, group.Key.CheckedOn, [.. group],
                [.. group.Key.Sources.Select(s => new RetentionSourceDto(s.Title, s.PublishedOn, s.Url))]))]);
    }

    public async Task SaveAsync(int years, int? seenId, CancellationToken cancellationToken)
    {
        var current = await CurrentAsync(cancellationToken);
        if (IsWritten(current, years, seenId))
        {
            return;
        }

        if (current?.Id != seenId)
        {
            throw Changed();
        }

        var userId = user.RequiredUserId;
        db.Add(new RetentionSetting
        {
            Years = years,
            PreviousId = seenId,
            SetAtUtc = clock.GetUtcNow().UtcDateTime,
            SetByUserId = userId,
            SetByName = await platform.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).SingleAsync(cancellationToken),
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            // Denetimden sonra araya giren istek: ya bu seçimin kendisi ya da başka bir süre.
            db.ChangeTracker.Clear();
            if (!IsWritten(await CurrentAsync(cancellationToken), years, seenId))
            {
                throw Changed();
            }
        }
    }

    /// <summary>İstenen süre zaten geçerli mi: hiç değişmemiş ya da yanıtı ulaşmayan istek yinelenmiştir.</summary>
    private static bool IsWritten(RetentionSetting? current, int years, int? seenId) =>
        (current?.Years ?? RetentionSetting.DefaultYears) == years && (current?.Id == seenId || current?.PreviousId == seenId);

    private Task<RetentionSetting?> CurrentAsync(CancellationToken cancellationToken) =>
        db.Set<RetentionSetting>().AsNoTracking().OrderByDescending(s => s.Id).FirstOrDefaultAsync(cancellationToken);

    private static ConflictException Changed() => new(
        "Saklama süresi bu arada değiştirildi. Güncel süreyi görüp yeniden seçin.", ErrorCodes.RecordChanged);
}
