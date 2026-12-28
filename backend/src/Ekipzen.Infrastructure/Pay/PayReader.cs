using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

/// <remarks>Hiçbir tutar saklanmaz: puantaj, kural ya da ücret düzelince hesap da kendiliğinden düzelir.</remarks>
public sealed class PayReader(TenantDbContext db, ITimesheetReader timesheets, WageMapper mapper) : IPayReader
{
    public async Task<EmployeePayDto> OfEmployeeAsync(
        int employeeId, TimesheetMonth month, CancellationToken cancellationToken)
    {
        var first = month.First;
        var contractStart = await db.ReadContractStartAsync(employeeId, first, cancellationToken);
        var totals = (await timesheets.OfEmployeeAsync(employeeId, month, cancellationToken)).Totals;
        var rules = await db.Set<PayRule>().AsNoTracking()
            .Where(r => (r.EmployeeId == null || r.EmployeeId == employeeId) && r.EffectiveFrom <= first)
            .ToListAsync(cancellationToken);
        var wages = await db.Set<EmployeeWage>().AsNoTracking()
            .Where(w => w.EmployeeId == employeeId && w.EffectiveFrom <= first)
            .ToListAsync(cancellationToken);

        var stored = wages.InForce(first, contractStart);
        var wage = stored is null ? null : mapper.Read(stored);
        var rates = PayRates.Of(rules, employeeId, first, contractStart);
        var pay = ExtraPay.Calculate(totals, rates, wage, isWageUnreadable: stored is not null && wage is null);
        return new EmployeePayDto(
            wage, pay.UsesHourlyWage ? rates.Find(PayItem.MonthlyHours) : null, pay.Lines, pay.Total, pay.Notices);
    }
}
