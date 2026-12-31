using System.Diagnostics.CodeAnalysis;

namespace Ekipzen.Domain.Payroll.Statutory;

/// <summary>Bir tutarın okunduğu resmî metin.</summary>
public sealed record StatutorySource(string Title, DateOnly PublishedOn, string Url);

/// <summary>Oranlar kesirdir: %14 için 0,14.</summary>
public sealed record PremiumFigures
{
    /// <summary>Prime esas kazancın aylık üst sınırı. Alt sınır asgari ücrettir.</summary>
    public required decimal MonthlyCeiling { get; init; }

    public required decimal EmployeeRate { get; init; }

    public required decimal EmployeeUnemploymentRate { get; init; }

    /// <summary>İndirimsiz işveren payı.</summary>
    public required decimal EmployerRate { get; init; }

    public required decimal EmployerUnemploymentRate { get; init; }

    /// <summary>İşveren payından Hazine'nin karşıladığı pay: imalat dışındaki işyerleri.</summary>
    public required decimal GeneralDiscountRate { get; init; }

    /// <summary>İşveren payından Hazine'nin karşıladığı pay: imalat işyerleri.</summary>
    public required decimal ManufacturingDiscountRate { get; init; }
}

/// <summary>Yıl sonunda tek tebliğle açıklanan gelir vergisi tutarları.</summary>
public sealed record TaxFigures
{
    public required IncomeTaxTariff Tariff { get; init; }

    public required decimal DailyMealExemption { get; init; }

    public required decimal FirstDegreeDisabilityDeduction { get; init; }

    public required decimal SecondDegreeDisabilityDeduction { get; init; }

    public required decimal ThirdDegreeDisabilityDeduction { get; init; }
}

/// <summary>
/// Bütün tutarların değişmeden geçerli olduğu aylar. Tutarlardan biri değişince yeni bir dönem açılır, eskisi olduğu
/// gibi kalır: geçmiş ay hep kendi tutarlarıyla hesaplanır.
/// </summary>
public sealed record StatutoryPeriod
{
    /// <summary>İlk ayın ilk günü.</summary>
    public required DateOnly From { get; init; }

    /// <summary>Son ayın ilk günü. Boş bırakılamaz: sonraki yıl eski tutarlarla hesaplanmasın.</summary>
    public required DateOnly LastMonth { get; init; }

    /// <summary>Tutarların kaynaklarıyla karşılaştırıldığı gün. Boşsa dönem kesinleşmemiştir ve hesaba girmez.</summary>
    public DateOnly? VerifiedOn { get; init; }

    public required decimal MonthlyMinimumWage { get; init; }

    public required decimal StampTaxRate { get; init; }

    public required PremiumFigures Premium { get; init; }

    /// <summary>Tebliği yayımlanana kadar boştur.</summary>
    public TaxFigures? Tax { get; init; }

    /// <summary>
    /// Yemek yardımının primden istisna günlük tutarı. Kesinleşmiş dönemde boşsa tutar ay içinde değişmiştir; o ay
    /// yemek yardımı olan bordro hesaplanmaz.
    /// </summary>
    public decimal? DailyMealPremiumExemption { get; init; }

    /// <summary>Kesinleşmemiş dönemde beklenen metinler.</summary>
    public IReadOnlyList<string> Awaiting { get; init; } = [];

    public required IReadOnlyList<StatutorySource> Sources { get; init; }

    [MemberNotNullWhen(true, nameof(Tax))]
    public bool IsConfirmed => VerifiedOn is not null && Tax is not null && Awaiting.Count == 0;

    /// <summary>Tam ayın asgari ücreti. Gelir ve damga vergisi alınmadığı için neti, sigorta payı düşülmüş halidir.</summary>
    public decimal MinimumWage(WageBasis basis) =>
        basis == WageBasis.Gross ? MonthlyMinimumWage : Levies.MinimumWageTaxBase(this);

    public bool Covers(DateOnly month) => From <= month && month <= LastMonth;
}
