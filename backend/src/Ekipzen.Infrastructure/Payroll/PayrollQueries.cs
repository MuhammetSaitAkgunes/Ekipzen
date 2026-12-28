using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

internal static class PayrollQueries
{
    /// <summary>
    /// Yürürlükteki onaylar: müşavir geri almamış ve dayandığı kapanış açılmamış. Çalışanın gördüğü de, sonraki aya devreden de
    /// yalnız bunlardan okunur.
    /// </summary>
    public static IQueryable<ApprovedPayroll> InForce(this IQueryable<ApprovedPayroll> payrolls) =>
        payrolls.Where(p => p.WithdrawnAtUtc == null && p.Closing!.ReopenedAtUtc == null);

    /// <inheritdoc cref="InForce(IQueryable{ApprovedPayroll})"/>
    public static IQueryable<ApprovedPayslip> InForce(this IQueryable<ApprovedPayslip> payslips) =>
        payslips.Where(p => p.Payroll!.WithdrawnAtUtc == null && p.Payroll.Closing!.ReopenedAtUtc == null);

    /// <summary>Ay kilidi altında çağrılır; arada onay verilemez.</summary>
    /// <exception cref="ConflictException">Ayın bordrosu onaylı.</exception>
    public static async Task EnsurePayrollOpenAsync(this TenantDbContext db, DateOnly month, CancellationToken cancellationToken)
    {
        if (await db.Set<ApprovedPayroll>().InForce().AnyAsync(p => p.Month == month, cancellationToken))
        {
            throw new ConflictException(
                "Bu ayın bordrosu onaylı. Değişiklik için önce müşavir onayını geri almalı.", ErrorCodes.PayrollApproved);
        }
    }

    public static Task<PayrollSettings?> FindSettingsAsync(
        this TenantDbContext db, DateOnly month, CancellationToken cancellationToken) =>
        db.Set<PayrollSettings>().AsNoTracking().Where(s => s.EffectiveFrom <= month)
            .OrderByDescending(s => s.EffectiveFrom).FirstOrDefaultAsync(cancellationToken);
}
