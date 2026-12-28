using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

public sealed class PayrollStatusStore(TenantDbContext db, PayrollStatusMapper mapper, ICurrentUser user, TimeProvider clock)
    : IPayrollStatusStore
{
    public async Task<IReadOnlyList<PayrollStatusDto>> ListAsync(int employeeId, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(clock.TodayInTurkey()).First;
        var contractStart = await db.ReadContractStartAsync(employeeId, month, cancellationToken);
        var statuses = await db.Set<EmployeePayrollStatus>().AsNoTracking()
            .Where(s => s.EmployeeId == employeeId)
            .OrderByDescending(s => s.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var current = statuses.InForce(month, contractStart);
        return statuses.ConvertAll(s => new PayrollStatusDto(s.EffectiveFrom, s.Version, s == current, mapper.Read(s)));
    }

    public async Task SaveAsync(
        int employeeId, DateOnly effectiveFrom, byte[]? version, PayrollStatusValues values, CancellationToken cancellationToken)
    {
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        await db.SaveTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken),
            version,
            isWritten: status => mapper.Read(status) == values,
            write: status => mapper.Write(values, status is null ? Add(employeeId, effectiveFrom) : MarkUpdated(status)),
            Changed,
            cancellationToken);
    }

    public async Task DeleteAsync(
        int employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken)
    {
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        await db.DeleteTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken), version, Changed, cancellationToken);
    }

    private EmployeePayrollStatus Add(int employeeId, DateOnly effectiveFrom)
    {
        var status = new EmployeePayrollStatus
        {
            EmployeeId = employeeId,
            EffectiveFrom = effectiveFrom,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            CreatedByUserId = user.RequiredUserId,
        };
        db.Add(status);
        return status;
    }

    private EmployeePayrollStatus MarkUpdated(EmployeePayrollStatus status)
    {
        status.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        status.UpdatedByUserId = user.RequiredUserId;
        return status;
    }

    private Task<EmployeePayrollStatus?> FindAsync(int employeeId, DateOnly effectiveFrom, CancellationToken cancellationToken) =>
        db.Set<EmployeePayrollStatus>()
            .FirstOrDefaultAsync(s => s.EmployeeId == employeeId && s.EffectiveFrom == effectiveFrom, cancellationToken);

    private static ConflictException Changed(bool exists) => new(
        exists
            ? "Bu ay için başka bir sigorta ve vergi durumu kayıtlı. Güncel kaydı açıp düzeltin."
            : "Bu kayıt bu arada silinmiş. Güncel kayıtlara bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);
}
