using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Domain.Payroll;

/// <summary>
/// Yurt içi özel sektörde standart 4/a çalışanının aylık bordrosu. Sonuç karşılaştırma içindir, resmî bordro mali
/// müşavirin programında kalır. Hesabı henüz bir mali müşavir onaylamadı (docs/bordro-hesabi.md).
/// </summary>
public sealed class PayrollCalculator(StatutoryCalendar calendar)
{
    /// <summary>Prim ve aylık ücret hesabında ay her zaman 30 gündür.</summary>
    internal const int FullMonthDays = 30;

    /// <summary>Ay hiç kimse için hesaplanamıyorsa nedeni.</summary>
    public PayrollRefusal? RefuseMonth(DateOnly month) =>
        calendar.Find(month) is { IsConfirmed: true } ? null : PayrollRules.MonthNotConfirmed(calendar.Find(month));

    public PayrollOutcome Calculate(PayrollInput input)
    {
        var period = calendar.Find(input.Month);
        if (period is not { IsConfirmed: true })
        {
            return PayrollOutcome.Refused(PayrollRules.MonthNotConfirmed(period));
        }

        var refusals = PayrollRules.Check(input, period);
        if (refusals.Count > 0)
        {
            return PayrollOutcome.Refused(refusals);
        }

        Levies LeviesOn(Earnings candidate) => Levies.On(candidate, input, period, period.Tax);

        var agreed = AgreedEarnings(input, input.Rates ?? PayRates.Statutory(input.Month));
        var earnings = input.Basis == WageBasis.Net
            ? GrossUp.Solve(agreed, candidate => LeviesOn(candidate).NetPay)
            : agreed;
        var levies = LeviesOn(earnings);
        refusals = PayrollRules.Check(earnings, levies, input, period);
        if (refusals.Count > 0)
        {
            return PayrollOutcome.Refused(refusals);
        }

        var statement = Statement(earnings, levies, input, period);
        return statement.AmountPayable < 0m
            ? PayrollOutcome.Refused(PayrollRules.DeductionsExceedNet)
            : PayrollOutcome.Calculated(statement);
    }

    /// <summary>Kararlaştırılan tutarlar; ücret net kararlaştırılmışsa hepsi nettir.</summary>
    private static Earnings AgreedEarnings(PayrollInput input, PayRates rates) => new()
    {
        [EarningKind.Wage] = input.MonthlyWage * input.PremiumDays / FullMonthDays,
        [EarningKind.Overtime] = rates.AmountOf(PayItem.Overtime, input.OvertimeHours, input.MonthlyWage),
        [EarningKind.ExtraHours] = rates.AmountOf(PayItem.ExtraHours, input.ExtraHours, input.MonthlyWage),
        [EarningKind.RestDayWork] = rates.AmountOf(PayItem.RestDayWork, input.RestDayWorkDays, input.MonthlyWage),
        [EarningKind.HolidayWork] = rates.AmountOf(PayItem.HolidayWork, input.HolidayWorkDays, input.MonthlyWage),
        [EarningKind.Bonus] = input.Bonus,
        [EarningKind.Transport] = input.TransportAllowance,
        [EarningKind.Other] = input.OtherEarnings,
        [EarningKind.Meal] = input.MealAllowance,
    };

    private static PayrollStatement Statement(
        Earnings earnings,
        Levies levies,
        PayrollInput input,
        StatutoryPeriod period)
    {
        var usesExemption = input.AppliesMinimumWageExemption && earnings.Total > 0m;
        return new PayrollStatement
        {
            Earnings = earnings,
            PremiumExemptMeal = levies.PremiumExemptMeal,
            PremiumBase = levies.PremiumBase,
            EmployeePremium = levies.EmployeePremium,
            EmployeeUnemployment = levies.EmployeeUnemployment,
            TaxExemptMeal = levies.TaxExemptMeal,
            DisabilityDeduction = levies.DisabilityDeduction,
            TaxBase = levies.TaxBase,
            CumulativeTaxBase = input.TaxBaseBefore + levies.TaxBase,
            CalculatedIncomeTax = levies.CalculatedIncomeTax,
            IncomeTaxExemption = levies.IncomeTaxExemption,
            CumulativeMinimumWageTaxBase =
                input.MinimumWageTaxBaseBefore + (usesExemption ? Levies.MinimumWageTaxBase(period) : 0m),
            CalculatedStampTax = levies.CalculatedStampTax,
            StampTax = levies.StampTax,
            NetPay = levies.NetPay,
            Garnishments = GarnishmentDeductions.From(levies.NetPay, input),
            OtherDeductions = input.OtherDeductions,
            // Tam pay ve Hazine'nin karşıladığı kısım ayrı ayrı yuvarlanır; tek oranla çarpmak bir kuruş şaşabiliyor.
            EmployerPremiumBeforeDiscount = Kurus.Round(levies.PremiumBase * period.Premium.EmployerRate),
            EmployerPremiumDiscount = Kurus.Round(levies.PremiumBase * DiscountRate(input.EmployerDiscount, period.Premium)),
            EmployerUnemployment = Kurus.Round(levies.PremiumBase * period.Premium.EmployerUnemploymentRate),
            Warnings = PayrollRules.Warnings(input),
        };
    }

    private static decimal DiscountRate(EmployerDiscount discount, PremiumFigures premium) => discount switch
    {
        EmployerDiscount.General => premium.GeneralDiscountRate,
        EmployerDiscount.Manufacturing => premium.ManufacturingDiscountRate,
        _ => 0m,
    };
}
