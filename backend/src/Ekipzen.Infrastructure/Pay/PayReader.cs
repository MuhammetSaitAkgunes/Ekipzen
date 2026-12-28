using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Infrastructure.Timesheets;

namespace Ekipzen.Infrastructure.Pay;

/// <remarks>
/// Açık ayda hiçbir tutar saklanmaz: puantaj, kural ya da ücret düzelince hesap da kendiliğinden düzelir. Kapalı ay donmuş
/// kayıttan okunur.
/// </remarks>
public sealed class PayReader(TenantDbContext db, LiveMonths months, LivePay pay, ClosedMonths closed) : IPayReader
{
    public async Task<EmployeePayDto> OfEmployeeAsync(
        int employeeId, TimesheetMonth month, CancellationToken cancellationToken)
    {
        if (await closed.FindClosingAsync(month, cancellationToken) is { } closing)
        {
            await db.EnsureEmployeeAsync(employeeId, cancellationToken);
            var frozen = await closed.FindPersonAsync(closing, employeeId, cancellationToken);
            return new EmployeePayDto([.. (frozen?.Employments ?? []).Select(ToDto)]);
        }

        var person = await months.OfEmployeeAsync(employeeId, month, cancellationToken)
            ?? throw new NotFoundException("Personel bulunamadı.");
        var periods = (await pay.ReadAsync([person], month, cancellationToken))[0];
        return new EmployeePayDto([.. periods.Select(p => ToDto(
            p.Period.Start, p.Period.End <= month.Last ? p.Period.End : null, p.Wage, p.Rates, p.ExtraPay.Lines, p.ExtraPay.Total, p.ExtraPay.Notices))]);
    }

    private static PeriodPayDto ToDto(ClosedEmployment frozen) => ToDto(
        frozen.HiredOn, frozen.LeftOn, frozen.Wage, PayRates.Restore(frozen.Rates), frozen.ExtraPay, frozen.ExtraPayTotal,
        frozen.PayNotices);

    private static PeriodPayDto ToDto(
        DateOnly hiredOn, DateOnly? leftOn, WageTerms? wage, PayRates rates, IReadOnlyList<PayLine> lines, decimal? total,
        IReadOnlyList<PayNotice> notices) => new(
        hiredOn, leftOn, wage, ExtraPay.UsesHourlyWage(lines) ? rates.Find(PayItem.MonthlyHours) : null, lines, total, notices);
}
