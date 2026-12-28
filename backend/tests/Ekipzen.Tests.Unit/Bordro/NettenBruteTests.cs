using Ekipzen.Domain.Payroll;
using FluentAssertions;
using static Ekipzen.Tests.Unit.Bordro.BordroOrnegi;

namespace Ekipzen.Tests.Unit.Bordro;

public sealed class NettenBruteTests
{
    /// <summary>
    /// Net kararlaştırılmış ücret, bütünüyle istisna yemek, bu ay aşılan 400.000 lira dilimi. Beklenen kalemler bu koddan
    /// değil, bütün aday brütleri dolaşan ayrı bir hesaptan alındı; 40.000 neti veren tek brüt budur.
    /// </summary>
    [Fact]
    public void NetUcret_HerKalemdeBagimsizHesaplaAyni()
    {
        var bordro = Hesapla(Girdi(40_000m) with
        {
            Basis = WageBasis.Net,
            MealAllowance = 6_600m,
            MealPayment = MealPayment.Card,
            MealDays = 22,
            WorkedDays = 22,
            EmployerDiscount = EmployerDiscount.General,
            TaxBaseBefore = 370_000m,
            MinimumWageTaxBaseBefore = 280_755m,
        });

        (bordro.Earnings[EarningKind.Wage], bordro.Earnings[EarningKind.Meal]).Should().Be((52_265.76m, 6_600m));
        (bordro.PremiumBase, bordro.EmployeePremium, bordro.EmployeeUnemployment)
            .Should().Be((52_265.76m, 7_317.21m, 522.66m));
        (bordro.TaxBase, bordro.CumulativeTaxBase).Should().Be((44_425.89m, 414_425.89m));
        (bordro.IncomeTaxExemption, bordro.StampTaxExemption).Should().Be((5_615.10m, 250.70m));
        (bordro.IncomeTax, bordro.StampTax, bordro.NetPay).Should().Be((4_279.89m, 146.00m, 46_600m));
        (bordro.EmployerPremium, bordro.EmployerUnemployment)
            .Should().Be((10_322.48m, 1_045.32m), "tam pay ve indirim ayrı yuvarlanır, %19,75 ile çarpmak 10.322,49 verirdi");
    }

    /// <summary>Kalemler sırayla brütleştirilir: önce ücret, öteki ödeme onun üstüne. Toplam, tek kalemdekiyle aynıdır.</summary>
    [Fact]
    public void Kalemler_SiraylaBrutlestirilir()
    {
        var girdi = Girdi(40_000m, 25) with
        {
            Basis = WageBasis.Net,
            TaxBaseBefore = 370_000m,
            MinimumWageTaxBaseBefore = 280_755m,
        };
        var yalnizUcret = Hesapla(girdi);

        var bordro = Hesapla(girdi with { OtherEarnings = 6_666.67m });

        bordro.Earnings[EarningKind.Wage].Should().Be(yalnizUcret.GrossPay);
        bordro.GrossPay.Should().Be(52_265.76m);
    }

    [Theory]
    [InlineData(100.05, true)]
    [InlineData(99.95, true)]
    [InlineData(100.06, false)]
    [InlineData(99.94, false)]
    public void DisBordroFarki_BesKurusaKadarGorulmez(decimal hesaplanan, bool ayni) =>
        ExternalStatementTolerance.Matches(hesaplanan, 100m).Should().Be(ayni);

    /// <summary>Dilim geçişi, tavan, eksik gün, engellilik ve ikinci işveren dahil, hiçbir net kuruş şaşmaz.</summary>
    [Fact]
    public void BulunanBrut_NetiKurusuKurusunaVerir()
    {
        var rastgele = new Random(20261228);
        for (var i = 0; i < 2_000; i++)
        {
            var gun = rastgele.Next(1, 31);
            var net = 28_075.50m + (rastgele.Next(0, 30_000_000) / 100m);
            var girdi = Girdi(net, gun) with
            {
                Basis = WageBasis.Net,
                TaxBaseBefore = rastgele.Next(0, 200_000_000) / 100m,
                MinimumWageTaxBaseBefore = 28_075.50m * rastgele.Next(0, 11),
                Disability = (DisabilityDegree)rastgele.Next(0, 4),
                AppliesMinimumWageExemption = i % 4 != 0,
            };

            Hesapla(girdi).NetPay.Should().Be(decimal.Round(net * gun / 30, 2, MidpointRounding.AwayFromZero), "{0}. deneme", i);
        }
    }

    /// <summary>Net kararlaştırılan bordroda ek ödemeler de nettir; sınırı aşan yemeğin de brütü bulunur.</summary>
    [Fact]
    public void EkOdemeler_NetTutariylaEleGecer()
    {
        var girdi = Girdi(45_000m) with
        {
            Basis = WageBasis.Net,
            OvertimeHours = 10m,
            Bonus = 2_500m,
            TransportAllowance = 1_000m,
            MealAllowance = 8_000m,
            MealPayment = MealPayment.Cash,
            MealDays = 22,
        };

        var bordro = Hesapla(girdi);

        bordro.NetPay.Should().Be(45_000m + 3_000m + 2_500m + 1_000m + 8_000m);
        bordro.Earnings[EarningKind.Meal].Should().BeGreaterThan(8_000m);
        Hesapla(girdi with
        {
            Basis = WageBasis.Gross,
            MonthlyWage = bordro.Earnings[EarningKind.Wage],
            OvertimeHours = 0m,
            Bonus = bordro.Earnings[EarningKind.Bonus],
            TransportAllowance = bordro.Earnings[EarningKind.Transport],
            OtherEarnings = bordro.Earnings[EarningKind.Overtime],
            MealAllowance = bordro.Earnings[EarningKind.Meal],
        }).NetPay.Should().Be(bordro.NetPay, "aynı brütler brütten nete de aynı neti verir");
    }
}
