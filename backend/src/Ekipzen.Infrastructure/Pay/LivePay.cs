using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Infrastructure.Timesheets;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

/// <summary>Kapanmamış ayda geçerli kural, ücret, sigorta durumu ve onlardan çıkan ek kazanç.</summary>
public sealed class LivePay(TenantDbContext db, WageMapper wageMapper, PayrollStatusMapper statusMapper)
{
    /// <param name="people">Hesaplanmış aylar. Kaç kişi olursa olsun üç sorgu yapılır.</param>
    /// <param name="month">Ay.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <returns>Kişi başına, ayda çalıştığı dönemler; sıra <paramref name="people"/> ile aynıdır.</returns>
    public async Task<List<IReadOnlyList<PeriodTerms>>> ReadAsync(
        IReadOnlyCollection<LiveMonth> people, TimesheetMonth month, CancellationToken cancellationToken)
    {
        // Tek kişide yalnız onunki, firmada hepsi okunur; numara listesi sorguya yazılmaz, bin kişide çok uzardı.
        var only = people.Count == 1 ? people.First().Employee.Id : (int?)null;
        var last = month.Last;
        var rules = (await db.Set<PayRule>().AsNoTracking()
            .Where(r => (r.EmployeeId == null || only == null || r.EmployeeId == only) && r.EffectiveFrom <= last)
            .ToListAsync(cancellationToken)).ToLookup(r => r.EmployeeId);
        var wages = (await db.Set<EmployeeWage>().AsNoTracking()
            .Where(w => (only == null || w.EmployeeId == only) && w.EffectiveFrom <= last)
            .ToListAsync(cancellationToken)).ToLookup(w => w.EmployeeId);
        var statuses = (await db.Set<EmployeePayrollStatus>().AsNoTracking()
            .Where(s => (only == null || s.EmployeeId == only) && s.EffectiveFrom <= last)
            .ToListAsync(cancellationToken)).ToLookup(s => s.EmployeeId);

        return [.. people.Select(person =>
        {
            var id = person.Employee.Id;
            PayRule[] own = [.. rules[null], .. rules[id]];
            return (IReadOnlyList<PeriodTerms>)
                [.. person.Result.Periods.Select(period => TermsOf(person, period, month.First, own, wages[id], statuses[id]))];
        })];
    }

    private PeriodTerms TermsOf(
        LiveMonth person, EmploymentPeriod period, DateOnly month, PayRule[] rules, IEnumerable<EmployeeWage> wages,
        IEnumerable<EmployeePayrollStatus> statuses)
    {
        var result = person.Result.In(period);
        var rates = PayRates.OfEmployee(rules, person.Employee.Id, person.Periods, period, month);
        var storedWage = wages.InForce(person.Periods, period, month);
        var wage = storedWage is null ? null : wageMapper.Read(storedWage);
        var storedStatus = statuses.InForce(person.Periods, period, month);
        return new PeriodTerms(
            period, result, rates, wage, storedWage is not null && wage is null,
            ExtraPay.Calculate(result.Totals, rates, wage, isWageUnreadable: storedWage is not null && wage is null),
            storedStatus is null ? null : statusMapper.Read(storedStatus), storedStatus is not null);
    }
}

/// <param name="Period">Ayda çalışılan bir dönem.</param>
/// <param name="Month">Yalnız o dönemin ayı.</param>
/// <param name="Rates">Uygulanan hesap değerleri.</param>
/// <param name="Wage">Geçerli ücret; yoksa ya da açılamıyorsa boş.</param>
/// <param name="IsWageUnreadable">Ücret kayıtlı ama açılamıyor.</param>
/// <param name="ExtraPay">Aylık ücrete eklenen kazançlar.</param>
/// <param name="Status">Sigorta ve vergi durumu; yoksa ya da açılamıyorsa boş.</param>
/// <param name="HasStatus">Durum kayıtlı.</param>
public sealed record PeriodTerms(
    EmploymentPeriod Period, EmployeeMonth Month, PayRates Rates, WageTerms? Wage, bool IsWageUnreadable, ExtraPay ExtraPay,
    PayrollStatusValues? Status, bool HasStatus)
{
    public bool IsStatusUnreadable => HasStatus && Status is null;

    public override string ToString() => nameof(PeriodTerms);
}
