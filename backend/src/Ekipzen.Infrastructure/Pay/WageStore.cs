using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

public sealed class WageStore(TenantDbContext db, WageMapper mapper, ICurrentUser user, TimeProvider clock) : IWageStore
{
    public async Task<WagesDto> ListAsync(int employeeId, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(clock.TodayInTurkey()).First;
        var periods = await db.ReadPeriodsAsync(employeeId, cancellationToken);
        var wages = await db.Set<EmployeeWage>().AsNoTracking()
            .Where(w => w.EmployeeId == employeeId)
            .OrderByDescending(w => w.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var current = wages.InForce(periods, PayTerms.Current(periods, month), month);
        return new WagesDto(periods.Rehires(), wages.ConvertAll(w =>
            new WageDto(w.EffectiveFrom, w.Version, w == current, mapper.Read(w)?.Amount, w.Basis)));
    }

    /// <remarks>Personelin satırını kilitler: giriş günü denetlendikten sonra değişmez.</remarks>
    public async Task SaveAsync(
        int employeeId, DateOnly effectiveFrom, byte[]? version, WageTerms wage, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var periods = await db.ReadPeriodsAsync(employeeId, cancellationToken);
        await db.SaveTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken),
            version,
            isWritten: stored => mapper.Read(stored) == wage,
            write: stored =>
            {
                stored = stored is null ? Add(employeeId, effectiveFrom, periods) : MarkUpdated(stored);
                stored.AmountProtected = mapper.Protect(wage.Amount);
                stored.Basis = wage.Basis;
            },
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

    private EmployeeWage Add(int employeeId, DateOnly effectiveFrom, IReadOnlyList<EmploymentPeriod> periods)
    {
        periods.EnsureStartsPeriod(effectiveFrom);
        var wage = new EmployeeWage
        {
            EmployeeId = employeeId,
            EffectiveFrom = effectiveFrom,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            CreatedByUserId = user.RequiredUserId,
        };
        db.Add(wage);
        return wage;
    }

    private EmployeeWage MarkUpdated(EmployeeWage wage)
    {
        wage.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        wage.UpdatedByUserId = user.RequiredUserId;
        return wage;
    }

    private Task<EmployeeWage?> FindAsync(int employeeId, DateOnly effectiveFrom, CancellationToken cancellationToken) =>
        db.Set<EmployeeWage>()
            .FirstOrDefaultAsync(w => w.EmployeeId == employeeId && w.EffectiveFrom == effectiveFrom, cancellationToken);

    private static ConflictException Changed(bool exists) => new(
        exists
            ? "Bu ay için başka bir ücret kayıtlı. Güncel ücreti açıp düzeltin."
            : "Bu ücret bu arada silinmiş. Güncel ücretlere bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);
}
