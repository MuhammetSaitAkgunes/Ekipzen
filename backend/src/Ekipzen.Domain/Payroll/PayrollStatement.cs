namespace Ekipzen.Domain.Payroll;

/// <summary>Bordro hesaplandı, ama biri bakmalı.</summary>
public enum PayrollWarning
{
    /// <summary>Yemek günü çalışılan günden çok. İstisna girilen yemek gününe göre uygulandı, fazlası istisna olmamalı.</summary>
    MealDaysExceedWorkedDays,

    /// <summary>Yemek yardımı var, çalışılan gün verilmemiş; ikisi karşılaştırılamadı.</summary>
    WorkedDaysMissing,
}

/// <summary>
/// Hesaplanan bordro, kalem kalem: karşılaştırma yalnız net üzerinden değil her satırda yapılabilsin.
/// Resmî bordro değildir.
/// </summary>
public sealed record PayrollStatement
{
    /// <summary>Brüt kazanç kalemleri. Ücret net kararlaştırılmışsa bulunan brütler.</summary>
    public required Earnings Earnings { get; init; }

    public decimal GrossPay => Earnings.Total;

    /// <summary>Yemek yardımının prime tabi olmayan kısmı.</summary>
    public required decimal PremiumExemptMeal { get; init; }

    public required decimal PremiumBase { get; init; }

    public required decimal EmployeePremium { get; init; }

    public required decimal EmployeeUnemployment { get; init; }

    /// <summary>Yemek yardımının gelir ve damga vergisine tabi olmayan kısmı.</summary>
    public required decimal TaxExemptMeal { get; init; }

    public required decimal DisabilityDeduction { get; init; }

    /// <summary>Bu ayın gelir vergisi matrahı.</summary>
    public required decimal TaxBase { get; init; }

    /// <summary>Bu ayla birlikte yıl içi matrah; sonraki ayın girdisidir.</summary>
    public required decimal CumulativeTaxBase { get; init; }

    /// <summary>Asgari ücret istisnası düşülmeden önceki vergi.</summary>
    public required decimal CalculatedIncomeTax { get; init; }

    public required decimal IncomeTaxExemption { get; init; }

    public decimal IncomeTax => CalculatedIncomeTax - IncomeTaxExemption;

    /// <summary>Bu ayla birlikte istisnanın asgari ücret matrahı; sonraki ayın girdisidir.</summary>
    public required decimal CumulativeMinimumWageTaxBase { get; init; }

    public required decimal CalculatedStampTax { get; init; }

    public decimal StampTaxExemption => CalculatedStampTax - StampTax;

    public required decimal StampTax { get; init; }

    /// <summary>Yasal kesintilerden sonra kalan net; icra ve öteki kesintiler düşülmemiştir.</summary>
    public required decimal NetPay { get; init; }

    public required IReadOnlyList<GarnishmentLine> Garnishments { get; init; }

    public decimal GarnishmentTotal => Garnishments.Sum(line => line.Total);

    public required decimal OtherDeductions { get; init; }

    /// <summary>Çalışanın eline geçen.</summary>
    public decimal AmountPayable => NetPay - GarnishmentTotal - OtherDeductions;

    /// <summary>İndirimsiz işveren payı.</summary>
    public required decimal EmployerPremiumBeforeDiscount { get; init; }

    public required decimal EmployerPremiumDiscount { get; init; }

    public decimal EmployerPremium => EmployerPremiumBeforeDiscount - EmployerPremiumDiscount;

    public required decimal EmployerUnemployment { get; init; }

    public decimal EmployerCost => GrossPay + EmployerPremium + EmployerUnemployment;

    public required IReadOnlyList<PayrollWarning> Warnings { get; init; }

    /// <summary>Record'un kendi metni bütün alanları yazar; ücret bilgisi günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(PayrollStatement);
}
