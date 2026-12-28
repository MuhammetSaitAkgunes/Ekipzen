using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Closing;

public sealed class MonthClosingStore(
    TenantDbContext db, PlatformDbContext platform, ClosingDrafts drafts, ClosedRecordMapper mapper, ICurrentUser user,
    ICurrentAccess access, TimeProvider clock) : IMonthClosingStore
{
    public async Task CloseAsync(
        TimesheetMonth month, Guid requestId, string fingerprint, CancellationToken cancellationToken)
    {
        // Ad öteki veritabanındadır; kilit alındıktan sonra okunsaydı firmanın yazmaları onu da beklerdi.
        var actor = await ReadActorAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.HoldMonthsAsync(cancellationToken);
        if (await IsAlreadyClosedAsync(month, requestId, cancellationToken))
        {
            return;
        }

        var draft = await drafts.ReadAsync(month, cancellationToken);
        if (draft.IsBlocked)
        {
            throw new ConflictException(
                "Ay kapatılamadı: listede önce düzeltilmesi gereken kayıtlar var.", ErrorCodes.ClosingBlocked);
        }

        if (draft.Fingerprint() != fingerprint)
        {
            throw new ConflictException(
                "Ay kapatılmadı: siz listeye bakarken bu ayın sayıları değişti. Güncel listeyi görüp yeniden onaylayın.",
                ErrorCodes.RecordChanged);
        }

        var closing = new MonthClosing
        {
            Month = month.First,
            CreationRequestId = requestId,
            ClosedAtUtc = clock.GetUtcNow().UtcDateTime,
            ClosedByUserId = actor.UserId,
            ClosedByName = actor.Name,
        };
        foreach (var (employeeId, text) in draft.Records)
        {
            closing.Freeze(employeeId, mapper.Protect(text));
        }

        db.Add(closing);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ReopenAsync(
        TimesheetMonth month, int closingId, string reason, CancellationToken cancellationToken)
    {
        var actor = await ReadActorAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.HoldMonthsAsync(cancellationToken);
        var first = month.First;
        var closing = await db.Set<MonthClosing>()
            .FirstOrDefaultAsync(c => c.Id == closingId && c.Month == first, cancellationToken)
            ?? throw new NotFoundException("Bu ayın böyle bir kapanışı yok.");
        if (!closing.IsInForce)
        {
            // Yanıtı ulaşmayan istek yinelenmiştir; ikinci kez yazılmaz.
            if (closing.ReopenedByUserId == actor.UserId && mapper.ReadReason(closing) == reason)
            {
                return;
            }

            throw new ConflictException("Bu ay daha önce geri açılmış.", ErrorCodes.RecordChanged);
        }

        closing.Reopen(clock.GetUtcNow().UtcDateTime, actor, mapper.ProtectReason(reason));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <returns>Aynı gönderim ayı zaten kapatmışsa <c>true</c>.</returns>
    private async Task<bool> IsAlreadyClosedAsync(TimesheetMonth month, Guid requestId, CancellationToken cancellationToken)
    {
        var first = month.First;
        var found = await db.Set<MonthClosing>().AsNoTracking()
            .Where(c => c.CreationRequestId == requestId || (c.Month == first && c.ReopenedAtUtc == null))
            .ToListAsync(cancellationToken);
        if (found.Exists(c => c.CreationRequestId == requestId && c.Month == first && c.IsInForce))
        {
            return true;
        }

        return found.Count == 0
            ? false
            : throw new ConflictException(
                found.Exists(c => c.CreationRequestId != requestId)
                    ? "Bu ay zaten kapatılmış."
                    : "Bu onay daha önce kullanılmış. Güncel listeyi görüp yeniden onaylayın.",
                ErrorCodes.RecordChanged);
    }

    private async Task<ClosingActor> ReadActorAsync(CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var name = await platform.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).SingleAsync(cancellationToken);
        return new ClosingActor(userId, name, access.Role);
    }
}
