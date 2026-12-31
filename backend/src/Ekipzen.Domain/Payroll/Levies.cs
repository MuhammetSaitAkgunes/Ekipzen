using Ekipzen.Domain.Payroll.Statutory;

namespace Ekipzen.Domain.Payroll;

/// <summary>Brüt kazançtan çalışanın sigorta payı, gelir vergisi ve damga vergisi.</summary>
internal sealed record Levies
{
    public required decimal PremiumExemptMeal { get; init; }

    public required decimal PremiumBase { get; init; }

    public required decimal EmployeePremium { get; init; }

    public required decimal EmployeeUnemployment { get; init; }

    public required decimal TaxExemptMeal { get; init; }

    public required decimal DisabilityDeduction { get; init; }

    public required decimal TaxBase { get; init; }

    public required decimal CalculatedIncomeTax { get; init; }

    public required decimal IncomeTaxExemption { get; init; }

    public required decimal CalculatedStampTax { get; init; }

    public required decimal StampTax { get; init; }

    public required decimal NetPay { get; init; }

    public static Levies On(Earnings earnings, PayrollInput input, StatutoryPeriod period, TaxFigures tax)
    {
        var meal = earnings[EarningKind.Meal];
        var premiumExemptMeal = Math.Min(meal, (period.DailyMealPremiumExemption ?? 0m) * input.MealDays);
        var premiumBase = Math.Min(earnings.Total - premiumExemptMeal, Ceiling(input, period));
        var premium = Kurus.Round(premiumBase * period.Premium.EmployeeRate);
        var unemployment = Kurus.Round(premiumBase * period.Premium.EmployeeUnemploymentRate);

        var taxExemptMeal = Math.Min(meal, tax.DailyMealExemption * input.MealDays);
        var beforeDisability = Math.Max(earnings.Total - taxExemptMeal - premium - unemployment, 0m);
        var disability = Math.Min(beforeDisability, DisabilityAmount(input.Disability, tax));
        var taxBase = beforeDisability - disability;
        var incomeTax = MonthlyTax(tax.Tariff, input.TaxBaseBefore, taxBase);
        var incomeTaxExemption = input.AppliesMinimumWageExemption
            ? Math.Min(MonthlyTax(tax.Tariff, input.MinimumWageTaxBaseBefore, MinimumWageTaxBase(period)), incomeTax)
            : 0m;

        // İstisna edilen yemek damga vergisinden de istisnadır (488 sayılı Kanun, (2) sayılı tablo IV/34; Tebliğ 319, Örnek 6).
        var stampBase = earnings.Total - taxExemptMeal;
        var calculatedStampTax = Kurus.Round(stampBase * period.StampTaxRate);
        var stampTax = input.AppliesMinimumWageExemption
            ? Kurus.Round(Math.Max(stampBase - period.MonthlyMinimumWage, 0m) * period.StampTaxRate)
            : calculatedStampTax;

        return new Levies
        {
            PremiumExemptMeal = premiumExemptMeal,
            PremiumBase = premiumBase,
            EmployeePremium = premium,
            EmployeeUnemployment = unemployment,
            TaxExemptMeal = taxExemptMeal,
            DisabilityDeduction = disability,
            TaxBase = taxBase,
            CalculatedIncomeTax = incomeTax,
            IncomeTaxExemption = incomeTaxExemption,
            CalculatedStampTax = calculatedStampTax,
            StampTax = stampTax,
            NetPay = earnings.Total - premium - unemployment - (incomeTax - incomeTaxExemption) - stampTax,
        };
    }

    public static decimal Ceiling(PayrollInput input, StatutoryPeriod period) =>
        Kurus.Round(period.Premium.MonthlyCeiling * input.PremiumDays / PayrollCalculator.FullMonthDays);

    public static decimal MinimumWageTaxBase(StatutoryPeriod period) =>
        period.MonthlyMinimumWage
        - Kurus.Round(period.MonthlyMinimumWage * period.Premium.EmployeeRate)
        - Kurus.Round(period.MonthlyMinimumWage * period.Premium.EmployeeUnemploymentRate);

    /// <summary>Önceki aylardan <paramref name="before"/> matrahla gelen ayın vergisi.</summary>
    public static decimal MonthlyTax(IncomeTaxTariff tariff, decimal before, decimal monthBase) =>
        Kurus.Round(tariff.TaxOn(before + monthBase) - tariff.TaxOn(before));

    private static decimal DisabilityAmount(DisabilityDegree degree, TaxFigures tax) => degree switch
    {
        DisabilityDegree.First => tax.FirstDegreeDisabilityDeduction,
        DisabilityDegree.Second => tax.SecondDegreeDisabilityDeduction,
        DisabilityDegree.Third => tax.ThirdDegreeDisabilityDeduction,
        _ => 0m,
    };
}
