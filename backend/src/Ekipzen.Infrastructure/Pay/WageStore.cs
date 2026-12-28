using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

public sealed class WageStore(TenantDbContext db, WageMapper mapper, ICurrentUser user, TimeProvider clock) : IWageStore
{
    public async Task<IReadOnlyList<WageDto>> ListAsync(int employeeId, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(clock.TodayInTurkey()).First;
        var contractStart = await db.ReadContractStartAsync(employeeId, month, cancellationToken);
        var wages = await db.Set<EmployeeWage>().AsNoTracking()
            .Where(w => w.EmployeeId == employeeId)
            .OrderByDescending(w => w.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var current = wages.InForce(month, contractStart);
        return wages.ConvertAll(w =>
            new WageDto(w.EffectiveFrom, w.Version, w == current, mapper.Read(w)?.Amount, w.Basis));
    }

    public async Task SaveAsync(
        int employeeId, DateOnly effectiveFrom, byte[]? version, WageTerms wage, CancellationToken cancellationToken)
    {
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        var stored = await FindAsync(employeeId, effectiveFrom, cancellationToken);

        // Yanıtı ulaşmayan istek yeniden gelir; sonucu zaten yazılmışsa çakışma değildir.
        if (stored is not null && mapper.Read(stored) == wage)
        {
            return;
        }

        if (!stored.IsRead(version))
        {
            throw Changed(stored is not null);
        }

        stored = stored is null ? Add(employeeId, effectiveFrom) : MarkUpdated(stored);
        stored.AmountProtected = mapper.Protect(wage.Amount);
        stored.Basis = wage.Basis;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsDuplicateKey(ex))
        {
            // Okuma ile yazma arasına giren istek bu gönderimin kendisi olabilir.
            db.ChangeTracker.Clear();
            stored = await FindAsync(employeeId, effectiveFrom, cancellationToken);
            if (stored is null || mapper.Read(stored) != wage)
            {
                throw Changed(stored is not null);
            }
        }
    }

    public async Task DeleteAsync(
        int employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken)
    {
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        await db.DeleteTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken), version, Changed, cancellationToken);
    }

    private EmployeeWage Add(int employeeId, DateOnly effectiveFrom)
    {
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
