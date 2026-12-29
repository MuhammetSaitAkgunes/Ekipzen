using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;

namespace Ekipzen.Application.Features.Payroll;

public static class PayslipMapping
{
    public static PayslipDto ToDto(this Payslip payslip) => new(
        payslip.HiredOn, payslip.LeftOn, [.. payslip.Refusals.Select(r => r.Message)], payslip.Notices, payslip.Statement?.Warnings ?? [],
        payslip.Input?.Basis, payslip.TaxBasesFrom, payslip.Input?.AppliesMinimumWageExemption, ToAmounts(payslip),
        ToGarnishments(payslip),
        [.. payslip.Compare().Select(c => new ComparisonLineDto(c.Line, c.Calculated, c.External, c.Differs))]);

    public static PayrollPersonDto ToListItem(this Payslip payslip, string firstName, string lastName) => new(
        payslip.EmployeeId, firstName, lastName, payslip.HiredOn, payslip.Statement?.GrossPay, payslip.Statement?.NetPay,
        payslip.Statement?.AmountPayable, [.. payslip.Refusals.Select(r => r.Message)], payslip.Notices, payslip.Statement?.Warnings ?? [],
        payslip.Comparison, payslip.Compare().Count(c => c.Differs));

    /// <summary>Tutarı olan kazançlar, ekrandaki sırayla.</summary>
    public static IReadOnlyList<EarningDto> ListEarnings(this PayrollStatement statement) =>
        [.. Enum.GetValues<EarningKind>().Select(kind => new EarningDto(kind, statement.Earnings[kind])).Where(e => e.Amount > 0m)];

    private static PayslipAmountsDto? ToAmounts(Payslip payslip) => payslip is { Statement: { } s, Input: { } input }
        ? new PayslipAmountsDto(
            input.PremiumDays, input.WorkedDays, s.ListEarnings(), s.GrossPay, s.PremiumExemptMeal, s.PremiumBase, s.EmployeePremium,
            s.EmployeeUnemployment, s.TaxExemptMeal, s.DisabilityDeduction, s.TaxBase, s.CumulativeTaxBase, s.CalculatedIncomeTax,
            s.IncomeTaxExemption, s.IncomeTax, s.StampTaxExemption, s.StampTax, s.NetPay, s.GarnishmentTotal, s.OtherDeductions,
            s.AmountPayable, s.EmployerPremium, s.EmployerPremiumDiscount, s.EmployerUnemployment, s.EmployerCost)
        : null;

    private static List<PayslipGarnishmentDto> ToGarnishments(Payslip payslip) => payslip is { Statement: { } s, Input: { } input }
        ? [.. from line in s.Garnishments
              join claim in input.Garnishments on line.GarnishmentId equals claim.GarnishmentId
              select new PayslipGarnishmentDto(
                  line.GarnishmentId, claim.Type, line.State, line.CurrentAlimony, line.TowardDebt, claim.PaidTowardDebt)]
        : [];
}
