using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

public sealed class PayrollStatusStore(TenantDbContext db, PayrollStatusMapper mapper, ICurrentUser user, TimeProvider clock)
    : IPayrollStatusStore
{
    public async Task<PayrollStatusesDto> ListAsync(int employeeId, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(clock.TodayInTurkey());
        var periods = await db.ReadPeriodsAsync(employeeId, cancellationToken);
        var period = periods.LastOrDefault(p => p.Start <= month.Last) ?? periods[0];
        var statuses = await db.Set<EmployeePayrollStatus>().AsNoTracking()
            .Where(s => s.EmployeeId == employeeId)
            .OrderByDescending(s => s.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var current = statuses.InForce(periods, period, month.First);
        return new PayrollStatusesDto(
            [.. periods.Skip(1).Reverse().Select(p => new RehireDto(p.Start, PayTerms.TermsFrom(periods, p)))],
            statuses.ConvertAll(s => new PayrollStatusDto(s.EffectiveFrom, s.Version, s == current, mapper.Read(s))));
    }

    /// <remarks>Personelin satırını kilitler: giriş günü denetlendikten sonra değişmez, ayı kapatan işlem de aynı kilidi bekler.</remarks>
    public async Task SaveAsync(
        int employeeId, DateOnly effectiveFrom, byte[]? version, PayrollStatusValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var periods = await db.ReadPeriodsAsync(employeeId, cancellationToken);
        await db.SaveTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken),
            version,
            isWritten: status => mapper.Read(status) == values,
            write: status => mapper.Write(values, status is null ? Add(employeeId, effectiveFrom, periods) : MarkUpdated(status)),
            Changed,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(
        int employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        await db.DeleteTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken), version, Changed, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private EmployeePayrollStatus Add(int employeeId, DateOnly effectiveFrom, IReadOnlyList<EmploymentPeriod> periods)
    {
        if (effectiveFrom.Day != 1 && !periods.Skip(1).Any(period => period.Start == effectiveFrom))
        {
            throw new ValidationException([new ValidationFailure(
                nameof(SavePayrollStatusCommand.EffectiveFrom), "Geçerlilik ayın ilk gününden ya da yeniden işe giriş gününden başlar.")]);
        }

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
            ? "Bu tarih için başka bir sigorta ve vergi durumu kayıtlı. Güncel kaydı açıp düzeltin."
            : "Bu kayıt bu arada silinmiş. Güncel kayıtlara bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);
}
