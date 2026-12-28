namespace Ekipzen.Domain.Payroll.Statutory;

/// <remarks>
/// Yeni tutar eklemek: resmî metni okuyun, değiştiği aydan başlayan yeni bir dönem yazın, kaynağını ekleyin, metinle
/// karşılaştırdığınız günü <see cref="StatutoryPeriod.VerifiedOn"/> alanına yazın. Beklenti ya da tahmin yazılmaz.
/// </remarks>
public sealed partial class StatutoryCalendar
{
    private static readonly DateOnly CheckedOn = new(2026, 12, 28);

    private static readonly StatutorySource PremiumRateLaw = new(
        "7566 sayılı Kanun ve SGK Genelgesi 2026/1 (işveren payı, 2 ve 5 puan indirim)",
        new DateOnly(2025, 12, 19),
        "https://www.alomaliye.com/2026/01/07/sgk-genelgesi-2026-1/");

    private static readonly StatutorySource MealLaw = new(
        "7577 sayılı Kanun m. 10 (yemek yardımında primden istisna 300 TL, 17.4.2026), Resmî Gazete 33227",
        new DateOnly(2026, 4, 17),
        "https://www.resmigazete.gov.tr/eskiler/2026/04/20260417-21.htm");

    private static readonly StatutoryPeriod January2026 = new()
    {
        From = new DateOnly(2026, 1, 1),
        LastMonth = new DateOnly(2026, 3, 1),
        VerifiedOn = CheckedOn,
        MonthlyMinimumWage = 33_030m,
        OvertimeMultiplier = 1.5m,
        MonthlyWorkingHours = 225m,
        StampTaxRate = 0.00759m,
        Premium = new PremiumFigures
        {
            MonthlyCeiling = 297_270m,
            EmployeeRate = 0.14m,
            EmployeeUnemploymentRate = 0.01m,
            EmployerRate = 0.2175m,
            EmployerUnemploymentRate = 0.02m,
            GeneralDiscountRate = 0.02m,
            ManufacturingDiscountRate = 0.05m,
        },
        Tax = new TaxFigures
        {
            Tariff = new IncomeTaxTariff(
                new TaxBracket(190_000m, 0.15m),
                new TaxBracket(400_000m, 0.20m),
                new TaxBracket(1_500_000m, 0.27m),
                new TaxBracket(5_300_000m, 0.35m),
                new TaxBracket(null, 0.40m)),
            DailyMealExemption = 300m,
            FirstDegreeDisabilityDeduction = 12_000m,
            SecondDegreeDisabilityDeduction = 7_000m,
            ThirdDegreeDisabilityDeduction = 3_000m,
        },
        DailyMealPremiumExemption = 158m,
        Sources =
        [
            new StatutorySource(
                "ÇSGB, asgari ücretin net hesabı ve işverene maliyeti, 2026",
                new DateOnly(2026, 1, 1),
                "https://www.csgb.gov.tr/Media/gm2fekds/asgari-%C3%BCcret-2026.pdf"),
            new StatutorySource(
                "SGK, prime esas kazanç miktarları, 2026",
                new DateOnly(2026, 1, 14),
                "https://www.sgk.gov.tr/Content/Post/2e0c9e1a-2cfe-4456-af10-49d3de0c58ba/Prime-Esas-Kazanc-Miktarlari-2026-01-14-10-35-39"),
            new StatutorySource(
                "SGK Genelgesi 2026/2 (yemek yardımında primden istisna 158 TL)",
                new DateOnly(2026, 1, 7),
                "https://www.alomaliye.com/2026/01/08/sgk-genelgesi-2026-2/"),
            new StatutorySource(
                "Gelir Vergisi Genel Tebliği 332 (tarife, yemek, engellilik), Resmî Gazete 33124, 5. mükerrer",
                new DateOnly(2025, 12, 31),
                "https://www.alomaliye.com/2025/12/31/gelir-vergisi-genel-tebligi-seri-no-332-gvk-332/"),
            PremiumRateLaw,
        ],
    };

    /// <summary>Yemek yardımının primden istisna tutarı 17 Nisan'da 158 liradan 300 liraya çıktı.</summary>
    private static readonly StatutoryPeriod April2026 = January2026 with
    {
        From = new DateOnly(2026, 4, 1),
        LastMonth = new DateOnly(2026, 4, 1),
        DailyMealPremiumExemption = null,
        Sources = [.. January2026.Sources, MealLaw],
    };

    private static readonly StatutoryPeriod May2026 = April2026 with
    {
        From = new DateOnly(2026, 5, 1),
        LastMonth = new DateOnly(2026, 12, 1),
        DailyMealPremiumExemption = 300m,
    };

    /// <summary>
    /// Asgari ücret ve prim oranları yayımlandı. Tavan, 5510 sayılı Kanundaki dokuz kattır; damga oranı 2026'nınkidir.
    /// İkisini de doğrulayacak metin beklendiği için dönem hesaba girmez.
    /// </summary>
    private static readonly StatutoryPeriod Year2027 = new()
    {
        From = new DateOnly(2027, 1, 1),
        LastMonth = new DateOnly(2027, 12, 1),
        MonthlyMinimumWage = 42_966m,
        OvertimeMultiplier = 1.5m,
        MonthlyWorkingHours = 225m,
        StampTaxRate = 0.00759m,
        Premium = January2026.Premium with { MonthlyCeiling = 386_694m },
        Awaiting =
        [
            "Gelir Vergisi Genel Tebliği: vergi dilimleri, yemek istisnası, engellilik indirimi",
            "SGK genelgesi: prime esas kazanç sınırları ve yemek yardımında primden istisna tutar",
            "Damga Vergisi Kanunu Genel Tebliği: ücretlerde oranın değişmediği",
        ],
        Sources =
        [
            new StatutorySource(
                "Asgari Ücret Tespit Komisyonu Kararı 2026/1 (günlük 1.432,20 TL), Resmî Gazete 33471",
                new DateOnly(2026, 12, 25),
                "https://www.resmigazete.gov.tr/eskiler/2026/12/20261225-6-1.pdf"),
            new StatutorySource(
                "ÇSGB, asgari ücretin net hesabı ve işverene maliyeti, 2027",
                new DateOnly(2026, 12, 25),
                "https://www.csgb.gov.tr/tr/poco-pages/asgari-ucret/"),
            PremiumRateLaw,
        ],
    };

    public static StatutoryCalendar Official { get; } = new([January2026, April2026, May2026, Year2027]);
}
