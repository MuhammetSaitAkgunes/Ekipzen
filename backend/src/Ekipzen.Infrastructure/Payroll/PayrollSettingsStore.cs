using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

/// <remarks>Onaylı ayları etkileyebilir ama değiştirmez: onaylı bordro kullandığı ayarı kendi kaydında taşır.</remarks>
public sealed class PayrollSettingsStore(TenantDbContext db, ICurrentUser user, TimeProvider clock) : IPayrollSettingsStore
{
    public async Task<IReadOnlyList<PayrollSettingsDto>> ListAsync(CancellationToken cancellationToken) =>
        (await db.Set<PayrollSettings>().AsNoTracking().OrderByDescending(s => s.EffectiveFrom).ToListAsync(cancellationToken))
        .ConvertAll(s => s.ToDto());

    public async Task SaveAsync(
        DateOnly effectiveFrom, byte[]? version, MealPayment mealPayment, EmployerDiscount employerDiscount,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.ShareMonthsAsync(cancellationToken);
        var stored = await FindAsync(effectiveFrom, cancellationToken);
        if (stored?.MealPayment == mealPayment && stored.EmployerDiscount == employerDiscount)
        {
            return;
        }

        if (stored is null ? version is not null : version is null || !stored.Version.AsSpan().SequenceEqual(version))
        {
            throw Changed();
        }

        var (now, userId) = (clock.GetUtcNow().UtcDateTime, user.RequiredUserId);
        if (stored is null)
        {
            db.Add(new PayrollSettings
            {
                EffectiveFrom = effectiveFrom, MealPayment = mealPayment, EmployerDiscount = employerDiscount, UpdatedAtUtc = now,
                UpdatedByUserId = userId,
            });
        }
        else
        {
            (stored.MealPayment, stored.EmployerDiscount, stored.UpdatedAtUtc, stored.UpdatedByUserId) =
                (mealPayment, employerDiscount, now, userId);
        }

        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.ShareMonthsAsync(cancellationToken);
        if (await FindAsync(effectiveFrom, cancellationToken) is not { } stored)
        {
            return;
        }

        if (!stored.Version.AsSpan().SequenceEqual(version))
        {
            throw Changed();
        }

        db.Remove(stored);
        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private Task<PayrollSettings?> FindAsync(DateOnly effectiveFrom, CancellationToken cancellationToken) =>
        db.Set<PayrollSettings>().FirstOrDefaultAsync(s => s.EffectiveFrom == effectiveFrom, cancellationToken);

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsDuplicateKey(ex))
        {
            throw Changed();
        }
    }

    private static ConflictException Changed() => new(
        "Bu ayar siz bakarken değişti. Güncel ayarlara bakıp yeniden deneyin.", ErrorCodes.RecordChanged);
}

internal static class PayrollSettingsMapping
{
    public static PayrollSettingsDto ToDto(this PayrollSettings settings) =>
        new(settings.EffectiveFrom, settings.Version, settings.MealPayment, settings.EmployerDiscount);
}
