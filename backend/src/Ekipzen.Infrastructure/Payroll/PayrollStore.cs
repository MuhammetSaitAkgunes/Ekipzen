using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

/// <remarks>
/// Onay, ayın kapanış kilidini tek başına tutar (<see cref="MonthLock"/>): bordro ayrı sorgularla yeniden hesaplanırken ay
/// açılamaz, başka bir onay veremez, girdi ve icra kaydı yazılamaz.
/// </remarks>
public sealed class PayrollStore(
    TenantDbContext db, PlatformDbContext platform, PayrollDrafts drafts, PayrollRecordMapper mapper, ICurrentUser user, TimeProvider clock)
    : IPayrollStore
{
    public async Task ApproveAsync(
        TimesheetMonth month, Guid requestId, string fingerprint, bool acceptsOpenItems, CancellationToken cancellationToken)
    {
        // Ad öteki veritabanındadır; kilit alındıktan sonra okunsaydı firmanın yazmaları onu da beklerdi.
        var name = await ReadNameAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.HoldMonthsAsync(cancellationToken);
        if (await IsAlreadyApprovedAsync(month, requestId, cancellationToken))
        {
            return;
        }

        var draft = await drafts.ReadAsync(month, employeeId: null, cancellationToken)
            ?? throw new ConflictException(
                "Bordro onaylanmadı: ay kapalı değil. Firma yetkilisi önce ayı kapatmalı.", ErrorCodes.MonthNotClosed);
        EnsureCanBeApproved(draft, fingerprint, acceptsOpenItems);

        var payroll = new ApprovedPayroll
        {
            MonthClosingId = draft.ClosingId,
            Month = month.First,
            CreationRequestId = requestId,
            ApprovedAtUtc = clock.GetUtcNow().UtcDateTime,
            ApprovedByUserId = user.RequiredUserId,
            ApprovedByName = name,
        };
        foreach (var row in draft.Rows)
        {
            payroll.Freeze(row.Payslip, mapper.Protect(row.Payslip));
        }

        db.Add(payroll);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task WithdrawAsync(TimesheetMonth month, int payrollId, string reason, CancellationToken cancellationToken)
    {
        var name = await ReadNameAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.HoldMonthsAsync(cancellationToken);
        var first = month.First;
        var payroll = await db.Set<ApprovedPayroll>().Include(p => p.Closing)
            .FirstOrDefaultAsync(p => p.Id == payrollId && p.Month == first, cancellationToken)
            ?? throw new NotFoundException("Bu ayın böyle bir bordro onayı yok.");
        if (payroll.WithdrawnAtUtc is not null)
        {
            // Yanıtı ulaşmayan istek yinelenmiştir; ikinci kez yazılmaz.
            if (payroll.WithdrawnByUserId == user.RequiredUserId && mapper.ReadReason(payroll) == reason)
            {
                return;
            }

            throw new ConflictException("Bu onay daha önce geri alınmış.", ErrorCodes.RecordChanged);
        }

        if (!payroll.Closing!.IsInForce)
        {
            throw new ConflictException("Ay geri açıldığı için bu onay zaten geçersiz.", ErrorCodes.RecordChanged);
        }

        payroll.Withdraw(clock.GetUtcNow().UtcDateTime, user.RequiredUserId, name, mapper.ProtectReason(reason));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static void EnsureCanBeApproved(PayrollDraft draft, string fingerprint, bool acceptsOpenItems)
    {
        if (!draft.CanBeApproved)
        {
            throw new ConflictException(
                "Bordro onaylanmadı: bu ay hesaplanabilen kimse yok.", ErrorCodes.PayrollNotCalculated);
        }

        if (draft.Fingerprint() != fingerprint)
        {
            throw new ConflictException(
                "Bordro onaylanmadı: siz bakarken bu ayın bordrosu değişti. Güncel bordroyu görüp yeniden onaylayın.",
                ErrorCodes.RecordChanged);
        }

        if (draft.HasOpenItems && !acceptsOpenItems)
        {
            throw new ConflictException(
                "Hesaplanamayan, karşılaştırılmamış, farklı çıkan ya da önceki ayların eski haline dayanan kişiler var. Bunları gördüğünüzü işaretleyip yeniden onaylayın.",
                ErrorCodes.PayrollHasOpenItems);
        }
    }

    /// <returns>Aynı gönderim bordroyu zaten onaylamışsa <c>true</c>.</returns>
    private async Task<bool> IsAlreadyApprovedAsync(TimesheetMonth month, Guid requestId, CancellationToken cancellationToken)
    {
        var first = month.First;
        if (await db.Set<ApprovedPayroll>().InForce().AsNoTracking()
            .FirstOrDefaultAsync(p => p.Month == first, cancellationToken) is { } inForce)
        {
            return inForce.CreationRequestId == requestId
                ? true
                : throw new ConflictException("Bu ayın bordrosu zaten onaylı.", ErrorCodes.PayrollApproved);
        }

        return await db.Set<ApprovedPayroll>().AnyAsync(p => p.CreationRequestId == requestId, cancellationToken)
            ? throw new ConflictException(
                "Bu onay daha önce kullanılmış. Güncel bordroyu görüp yeniden onaylayın.", ErrorCodes.RecordChanged)
            : false;
    }

    private Task<string> ReadNameAsync(CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        return platform.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).SingleAsync(cancellationToken);
    }
}
