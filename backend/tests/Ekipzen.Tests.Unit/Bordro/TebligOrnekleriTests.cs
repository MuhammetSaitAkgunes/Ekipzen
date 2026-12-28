using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Statutory;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>
/// Gelir Vergisi Genel Tebliği 319'un (Resmî Gazete 27.1.2022, 31732) ay ay örnek tabloları. Tebliğ bütün yılı ocak
/// 2022'nin asgari ücretiyle hesaplar. Tutarlar yalnız bu testte durur, üretimde 2022 yoktur. Kapsam dışı kalan
/// örnekler: 4 (emekli), 12 (teşvik), 16-18 (kesintisiz ücret).
/// </summary>
public sealed class TebligOrnekleriTests
{
    private sealed record Ay(decimal Vergi, decimal Damga, decimal Net, PayrollInput Girdi);

    private static readonly StatutoryPeriod Donem2022 = new()
    {
        From = new DateOnly(2022, 1, 1),
        LastMonth = new DateOnly(2022, 12, 1),
        VerifiedOn = new DateOnly(2026, 12, 28),
        MonthlyMinimumWage = 5_004m,
        OvertimeMultiplier = 1.5m,
        MonthlyWorkingHours = 225m,
        StampTaxRate = 0.00759m,
        Premium = StatutoryCalendar.Official.Find(new DateOnly(2026, 1, 1))!.Premium with { MonthlyCeiling = 37_530m },
        Tax = new TaxFigures
        {
            Tariff = new IncomeTaxTariff(
                new TaxBracket(32_000m, 0.15m),
                new TaxBracket(70_000m, 0.20m),
                new TaxBracket(250_000m, 0.27m),
                new TaxBracket(880_000m, 0.35m),
                new TaxBracket(null, 0.40m)),
            DailyMealExemption = 100m,
            FirstDegreeDisabilityDeduction = 2_000m,
            SecondDegreeDisabilityDeduction = 1_170m,
            ThirdDegreeDisabilityDeduction = 1_000m,
        },
        DailyMealPremiumExemption = 100m,
        Sources = [],
    };

    [Fact]
    public void Ornek1_AsgariUcret() => Dogrula([.. Aylar(12, 0m, 0m, 4_253.40m, Ucret(5_004m))]);

    [Fact]
    public void Ornek2_AsgariUcretVeEkOdeme()
    {
        var girdi = Ucret(5_004m) with { OtherEarnings = 996m };
        Dogrula(
        [
            .. Aylar(6, 126.99m, 7.56m, 4_965.45m, girdi),
            new(311.99m, 7.56m, 4_780.45m, girdi),
            new(280.63m, 7.56m, 4_811.81m, girdi),
            .. Aylar(4, 169.32m, 7.56m, 4_923.12m, girdi),
        ]);
    }

    [Fact]
    public void Ornek3_IkramiyeAylarinSonrasindaDaVergiDogurur()
    {
        var ikramiyeli = Ucret(5_004m) with { Bonus = 10_000m };
        Dogrula(
        [
            new(1_275.00m, 75.90m, 11_402.50m, ikramiyeli),
            .. Aylar(4, 0m, 0m, 4_253.40m, Ucret(5_004m)),
            new(101.02m, 0m, 4_152.38m, Ucret(5_004m)),
            new(1_912.67m, 75.90m, 10_764.83m, ikramiyeli),
            new(111.31m, 0m, 4_142.09m, Ucret(5_004m)),
            .. Aylar(4, 0m, 0m, 4_253.40m, Ucret(5_004m)),
        ]);
    }

    [Fact]
    public void Ornek5_AsgariUcretinUstu() => Dogrula(
    [
        .. Aylar(4, 381.99m, 22.74m, 6_395.27m, Ucret(8_000m)),
        new(481.99m, 22.74m, 6_295.27m, Ucret(8_000m)),
        .. Aylar(2, 721.99m, 22.74m, 6_055.27m, Ucret(8_000m)),
        new(620.63m, 22.74m, 6_156.63m, Ucret(8_000m)),
        .. Aylar(2, 509.32m, 22.74m, 6_267.94m, Ucret(8_000m)),
        new(845.32m, 22.74m, 5_931.94m, Ucret(8_000m)),
        new(985.32m, 22.74m, 5_791.94m, Ucret(8_000m)),
    ]);

    /// <summary>
    /// Tablonun 2.122 liralık istisna sütunu (yemek, ulaşım kartı, kreş) burada yalnız yemek olarak, 1.000 liralık
    /// indirim sütunu (şahıs sigortası, engellilik) yalnız engellilik olarak verilir; hesap aynıdır.
    /// </summary>
    [Fact]
    public void Ornek6_IstisnaVeEngellilikIndirimi()
    {
        var girdi = Ucret(9_000m) with { MealAllowance = 2_122m, MealPayment = MealPayment.Card, MealDays = 22, Disability = DisabilityDegree.Third };
        Dogrula(
        [
            .. Aylar(4, 359.49m, 30.33m, 9_382.18m, girdi),
            new(421.99m, 30.33m, 9_319.68m, girdi),
            .. Aylar(2, 691.99m, 30.33m, 9_049.68m, girdi),
            new(590.63m, 30.33m, 9_151.04m, girdi),
            .. Aylar(2, 479.32m, 30.33m, 9_262.35m, girdi),
            new(699.82m, 30.33m, 9_041.85m, girdi),
            new(944.82m, 30.33m, 8_796.85m, girdi),
        ]);
    }

    /// <summary>İstisnanın matrahı takvimin ocağından değil, kişinin işe girdiği aydan birikir.</summary>
    [Fact]
    public void Ornek7_YilIcindeIseGiren() => Dogrula(
    [
        new(0m, 0m, 4_250.00m, Ucret(10_000m, 15)),
        .. Aylar(3, 636.99m, 37.92m, 7_825.09m, Ucret(10_000m)),
    ], ilkAy: 9);

    [Fact]
    public void Ornek8_AyIcindeAyrilan() => Dogrula(
    [
        .. Aylar(3, 891.99m, 53.10m, 9_254.91m, Ucret(12_000m)),
        new(1_331.99m, 53.10m, 8_814.91m, Ucret(12_000m)),
        .. Aylar(2, 1_401.99m, 53.10m, 8_744.91m, Ucret(12_000m)),
        new(1_499.99m, 53.10m, 8_646.91m, Ucret(12_000m)),
        new(178.63m, 0m, 3_221.37m, Ucret(12_000m, 10)),
    ]);

    [Fact]
    public void Ornek9_AydaOnBesGun()
    {
        Dogrula([.. Aylar(12, 0m, 0m, 3_400.00m, Ucret(8_000m, 15))]);
        Dogrula(
        [
            .. Aylar(6, 63.24m, 3.76m, 4_608.00m, Ucret(11_000m, 15)),
            new(99.49m, 3.76m, 4_571.75m, Ucret(11_000m, 15)),
            new(195.63m, 3.76m, 4_475.61m, Ucret(11_000m, 15)),
            .. Aylar(4, 84.32m, 3.76m, 4_586.92m, Ucret(11_000m, 15)),
        ]);
    }

    [Fact]
    public void Ornek10_IkinciIsverenIstisnaUygulamaz()
    {
        Dogrula(
        [
            .. Aylar(5, 254.49m, 15.15m, 5_680.36m, Ucret(7_000m)),
            new(439.49m, 15.15m, 5_495.36m, Ucret(7_000m)),
            new(551.99m, 15.15m, 5_382.86m, Ucret(7_000m)),
            new(450.63m, 15.15m, 5_484.22m, Ucret(7_000m)),
            .. Aylar(3, 339.32m, 15.15m, 5_595.53m, Ucret(7_000m)),
            new(437.32m, 15.15m, 5_497.53m, Ucret(7_000m)),
        ]);
        Dogrula([.. Aylar(12, 382.50m, 22.77m, 2_144.73m, Istisnasiz(Ucret(6_000m, 15)))]);
    }

    /// <summary>
    /// Prim tavanı ve bütün vergi dilimleri. Bu tabloda bir kuruş pay bırakılır, çünkü tablo kendi içinde de tutmaz:
    /// ocakta 94.370,50 - 18.342,03 - 721,02 = 75.307,45 ederken net 75.307,46 yazılmıştır; 33.029,675 lirayı ağustosta
    /// 33.029,68'e, eylülde 33.029,67'ye yuvarlar.
    /// </summary>
    [Fact]
    public void Ornek13_TavaninUstu() => Dogrula(
    [
        new(18_342.03m, 721.02m, 75_307.46m, Ucret(100_000m)),
        new(24_842.03m, 721.02m, 68_807.46m, Ucret(100_000m)),
        new(27_490.95m, 721.02m, 66_158.54m, Ucret(100_000m)),
        .. Aylar(4, 32_391.67m, 721.02m, 61_257.82m, Ucret(100_000m)),
        new(32_290.31m, 721.02m, 61_359.18m, Ucret(100_000m)),
        new(32_178.99m, 721.02m, 61_470.49m, Ucret(100_000m)),
        new(35_364.25m, 721.02m, 58_285.24m, Ucret(100_000m)),
        .. Aylar(2, 36_897.52m, 721.02m, 56_751.96m, Ucret(100_000m)),
    ], pay: 0.01m);

    [Fact]
    public void Ornek14_IkiIsveren()
    {
        Dogrula(
        [
            .. Aylar(3, 636.99m, 37.92m, 7_825.09m, Ucret(10_000m)),
            new(736.99m, 37.92m, 7_725.09m, Ucret(10_000m)),
            .. Aylar(3, 1_061.99m, 37.92m, 7_400.09m, Ucret(10_000m)),
            new(960.63m, 37.92m, 7_501.45m, Ucret(10_000m)),
            new(1_304.32m, 37.92m, 7_157.76m, Ucret(10_000m)),
            .. Aylar(3, 1_444.32m, 37.92m, 7_017.76m, Ucret(10_000m)),
        ]);
        var ikinci = Istisnasiz(Ucret(8_000m));
        Dogrula(
        [
            .. Aylar(4, 1_020.00m, 60.72m, 5_719.28m, ikinci),
            new(1_120.00m, 60.72m, 5_619.28m, ikinci),
            .. Aylar(5, 1_360.00m, 60.72m, 5_379.28m, ikinci),
            new(1_696.00m, 60.72m, 5_043.28m, ikinci),
            new(1_836.00m, 60.72m, 4_903.28m, ikinci),
        ]);
    }

    /// <summary>Temmuzun istisnasını eski işveren kullandığı için yenisi ağustosta, sıfırdan başlar.</summary>
    [Fact]
    public void Ornek15_AyIcindeIsverenDegistiren()
    {
        Dogrula(
        [
            .. Aylar(2, 1_274.49m, 75.87m, 11_399.64m, Ucret(15_000m)),
            new(1_586.99m, 75.87m, 11_087.14m, Ucret(15_000m)),
            .. Aylar(2, 1_911.99m, 75.87m, 10_762.14m, Ucret(15_000m)),
            new(2_366.99m, 75.87m, 10_307.14m, Ucret(15_000m)),
            new(1_083.24m, 18.94m, 5_272.82m, Ucret(15_000m, 15)),
        ]);
        Dogrula(
        [
            new(1_275.00m, 75.90m, 7_149.10m, Istisnasiz(Ucret(20_000m, 15))),
            new(1_911.99m, 113.82m, 14_974.19m, Ucret(20_000m)),
            new(2_436.99m, 113.82m, 14_449.19m, Ucret(20_000m)),
            new(2_761.99m, 113.82m, 14_124.19m, Ucret(20_000m)),
            new(3_216.99m, 113.82m, 13_669.19m, Ucret(20_000m)),
            new(3_951.99m, 113.82m, 12_934.19m, Ucret(20_000m)),
        ], ilkAy: 7);
    }

    private static PayrollInput Ucret(decimal ucret, int gun = 30) => BordroOrnegi.Girdi(ucret, gun);

    private static PayrollInput Istisnasiz(PayrollInput girdi) => girdi with { AppliesMinimumWageExemption = false };

    private static IEnumerable<Ay> Aylar(int kac, decimal vergi, decimal damga, decimal net, PayrollInput girdi) =>
        Enumerable.Repeat(new Ay(vergi, damga, net, girdi), kac);

    /// <summary>Ayları zincirler: her ay öncekinin yıl içi toplamlarıyla başlar.</summary>
    private static void Dogrula(IReadOnlyList<Ay> aylar, int ilkAy = 1, decimal pay = 0m)
    {
        var hesap = new PayrollCalculator(new StatutoryCalendar([Donem2022]));
        var (matrah, asgariMatrah) = (0m, 0m);
        for (var i = 0; i < aylar.Count; i++)
        {
            var bordro = hesap.Hesapla(aylar[i].Girdi with
            {
                Month = new DateOnly(2022, ilkAy + i, 1),
                TaxBaseBefore = matrah,
                MinimumWageTaxBaseBefore = asgariMatrah,
            });

            bordro.IncomeTax.Should().BeApproximately(aylar[i].Vergi, pay, "{0}. ay vergisi", ilkAy + i);
            bordro.StampTax.Should().Be(aylar[i].Damga, "{0}. ay damgası", ilkAy + i);
            bordro.NetPay.Should().BeApproximately(aylar[i].Net, pay, "{0}. ay neti", ilkAy + i);
            (matrah, asgariMatrah) = (bordro.CumulativeTaxBase, bordro.CumulativeMinimumWageTaxBase);
        }
    }
}
