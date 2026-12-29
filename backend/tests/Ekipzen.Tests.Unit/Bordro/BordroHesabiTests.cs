using Ekipzen.Domain.Payroll;
using FluentAssertions;
using static Ekipzen.Tests.Unit.Bordro.BordroOrnegi;

namespace Ekipzen.Tests.Unit.Bordro;

public sealed class BordroHesabiTests
{
    /// <summary>Asgari ücretin istisnası sabit tutar değildir; asgari ücretin kendi matrahı dilim değiştirdikçe artar.</summary>
    [Fact]
    public void AsgariUcretIstisnasi_YilIcindeDilimleArtar()
    {
        var matrah = 0m;
        var istisnalar = new List<decimal>();
        for (var ay = 1; ay <= 12; ay++)
        {
            var bordro = Hesapla(Girdi(33_030m) with
            {
                Month = new DateOnly(2026, ay, 1),
                TaxBaseBefore = matrah,
                MinimumWageTaxBaseBefore = matrah,
            });
            bordro.NetPay.Should().Be(28_075.50m);
            istisnalar.Add(bordro.IncomeTaxExemption);
            matrah = bordro.CumulativeMinimumWageTaxBase;
        }

        istisnalar.Should().Equal(
            [.. Enumerable.Repeat(4_211.33m, 6), 4_537.75m, .. Enumerable.Repeat(5_615.10m, 5)]);
    }

    /// <summary>Yıl değişince sıfırlanmayan değer istisnayı büyütür ve neti sessizce fazla gösterirdi.</summary>
    [Theory]
    [InlineData(1, 0, 0.01)]
    [InlineData(2, 28_075.50, 28_075.51)]
    [InlineData(12, 308_830.50, 308_830.51)]
    public void AsgariUcretMatrahi_OncekiAylarinToplaminiAsamaz(int ay, decimal enCok, decimal fazla)
    {
        var girdi = Girdi(60_000m) with { Month = new DateOnly(2026, ay, 1) };

        Hesapla(girdi with { MinimumWageTaxBaseBefore = enCok }).NetPay.Should().BePositive();
        Reddedilir(girdi with { MinimumWageTaxBaseBefore = fazla }, RefusalReason.InvalidInput);
    }

    /// <summary>10.000 lirası %15'ten, 32.500 lirası %20'den.</summary>
    [Fact]
    public void DilimDegisenAy_IkiOranlaVergilenir()
    {
        var bordro = Hesapla(Girdi(50_000m) with { TaxBaseBefore = 180_000m });

        bordro.TaxBase.Should().Be(42_500m);
        bordro.CalculatedIncomeTax.Should().Be(8_000m);
        bordro.CumulativeTaxBase.Should().Be(222_500m);
    }

    [Fact]
    public void PrimTavani_AsaninPrimiKesilmez_EksikGundeOranlanir()
    {
        Hesapla(Girdi(400_000m)).PremiumBase.Should().Be(297_270m);
        Hesapla(Girdi(400_000m, 15)).PremiumBase.Should().Be(148_635m);
    }

    [Fact]
    public void EksikGun_UcretiOranlar_IstisnayiOranlamaz()
    {
        var bordro = Hesapla(Girdi(66_060m, 20));

        bordro.Earnings[EarningKind.Wage].Should().Be(44_040m);
        bordro.IncomeTaxExemption.Should().Be(4_211.33m);
        bordro.StampTax.Should().Be(83.57m, "yalnız 33.030 lirayı aşan 11.010 lira vergilenir");
    }

    /// <summary>300 liranın üstü üç matraha da girer; altı hiçbirine girmez.</summary>
    [Fact]
    public void Yemek_GunlukSinirinUstuVergiVePrimeTabi()
    {
        var yemeksiz = Hesapla(Girdi(50_000m));
        var sinirda = Hesapla(Girdi(50_000m) with { MealAllowance = 6_600m, MealPayment = MealPayment.Cash, MealDays = 22 });
        var ustunde = Hesapla(Girdi(50_000m) with { MealAllowance = 7_000m, MealPayment = MealPayment.Cash, MealDays = 22 });

        sinirda.NetPay.Should().Be(yemeksiz.NetPay + 6_600m);
        (ustunde.PremiumExemptMeal, ustunde.TaxExemptMeal, ustunde.PremiumBase).Should().Be((6_600m, 6_600m, 50_400m));
        ustunde.TaxBase.Should().Be(42_840m);
        ustunde.CalculatedStampTax.Should().Be(382.54m);
    }

    /// <summary>17 Nisan 2026'ya kadar primde sınır 158, vergide 300 liraydı.</summary>
    [Fact]
    public void Yemek_MarttaPrimSiniriDahaDusuk()
    {
        var bordro = Hesapla(Girdi(50_000m) with { Month = new DateOnly(2026, 3, 1), MealAllowance = 7_000m, MealPayment = MealPayment.Cash, MealDays = 22 });

        (bordro.PremiumExemptMeal, bordro.TaxExemptMeal).Should().Be((3_476m, 6_600m));
        (bordro.PremiumBase, bordro.TaxBase).Should().Be((53_524m, 42_371.40m));
    }

    /// <summary>Sınırdaki kart 300 lira + KDV'dir; KDV'li 330 yazılırsa sınırı aşar ve yanlış hesaplanmaz, reddedilir.</summary>
    [Theory]
    [InlineData(11, 6_600.01)]
    [InlineData(11, 7_260)]
    [InlineData(3, 3_476.01)]
    public void YemekKarti_BrutUcretteSiniriAsarsaReddedilir(int ay, decimal tutar)
    {
        var girdi = Girdi(60_000m) with { Month = new DateOnly(2026, ay, 1), MealAllowance = tutar, MealDays = 22 };

        Reddedilir(girdi with { MealPayment = MealPayment.Card }, RefusalReason.NotSupported);
        Hesapla(girdi with { MealPayment = MealPayment.Cash }).NetPay.Should().BePositive();
    }

    /// <summary>Kartta aşan kısım net ödenmiş ücrettir; brütü bulunur ve kart tutarı çalışana eksiksiz kalır.</summary>
    [Fact]
    public void YemekKarti_SinirdaYaDaNetUcretteHesaplanir()
    {
        var kart = Girdi(60_000m) with { MealAllowance = 6_600m, MealPayment = MealPayment.Card, MealDays = 22 };
        Hesapla(kart).NetPay.Should().Be(47_356.63m + 6_600m);

        var bordro = Hesapla(kart with { Basis = WageBasis.Net, MonthlyWage = 47_356.63m, MealAllowance = 8_800m });
        (bordro.NetPay, bordro.IncomeTax, bordro.Earnings[EarningKind.Meal]).Should().Be((56_156.63m, 3_831.03m, 9_677.31m));
    }

    [Fact]
    public void Yemek_SinirinAyIcindeDegistigiNisandaReddedilir_YemeksizBordroHesaplanir()
    {
        var nisan = Girdi(50_000m) with { Month = new DateOnly(2026, 4, 1) };

        Hesapla(nisan).NetPay.Should().BePositive();
        Reddedilir(nisan with { MealAllowance = 6_600m, MealPayment = MealPayment.Cash, MealDays = 22 }, RefusalReason.NotSupported);
        Reddedilir(nisan with { MealAllowance = 6_600m, MealPayment = MealPayment.Card, MealDays = 22 }, RefusalReason.NotSupported);
    }

    /// <summary>İstisna yalnız çalışılan güne tanınır; fazla gün sessizce geçmez.</summary>
    [Theory]
    [InlineData(24, null)]
    [InlineData(25, null)]
    [InlineData(21, PayrollWarning.MealDaysExceedWorkedDays)]
    [InlineData(null, PayrollWarning.WorkedDaysMissing)]
    public void Yemek_CalisilanGundenCokGunIcinse_Uyarir(int? calisilan, PayrollWarning? uyari)
    {
        var girdi = Girdi(50_000m) with { WorkedDays = calisilan };
        PayrollWarning[] beklenen = uyari is null ? [] : [uyari.Value];

        Hesapla(girdi with { MealAllowance = 7_200m, MealPayment = MealPayment.Cash, MealDays = 24 }).Warnings.Should().Equal(beklenen);
        Hesapla(girdi).Warnings.Should().BeEmpty("yemek yardımı yoksa karşılaştırılacak bir şey de yoktur");
    }

    [Theory]
    [InlineData(DisabilityDegree.First, 12_000)]
    [InlineData(DisabilityDegree.Second, 7_000)]
    [InlineData(DisabilityDegree.Third, 3_000)]
    public void Engellilik_YalnizGelirVergisiMatrahindanDuser(DisabilityDegree derece, decimal indirim)
    {
        var bordro = Hesapla(Girdi(100_000m) with { Disability = derece });

        (bordro.DisabilityDeduction, bordro.TaxBase, bordro.PremiumBase).Should().Be((indirim, 85_000m - indirim, 100_000m));
        bordro.NetPay.Should().Be(Hesapla(Girdi(100_000m)).NetPay + (indirim * 0.15m));
    }

    [Fact]
    public void IkinciIsveren_IstisnaUygulamaz_MatrahiIlerletmez()
    {
        var bordro = Hesapla(Girdi(50_000m) with { AppliesMinimumWageExemption = false });

        (bordro.IncomeTaxExemption, bordro.StampTaxExemption).Should().Be((0m, 0m));
        (bordro.IncomeTax, bordro.StampTax, bordro.NetPay).Should().Be((6_375m, 379.50m, 35_745.50m));
        bordro.CumulativeMinimumWageTaxBase.Should().Be(0m);
    }

    /// <summary>45.000 / 225 x 10 saat x 1,5.</summary>
    [Fact]
    public void FazlaCalisma_YuzdeElliZamli() =>
        Hesapla(Girdi(45_000m) with { OvertimeHours = 10m }).Earnings[EarningKind.Overtime].Should().Be(3_000m);

    [Fact]
    public void Kalemler_NeteVeMaliyeteToplanir()
    {
        var bordro = Hesapla(Girdi(61_234.56m, 27) with
        {
            OvertimeHours = 7.5m,
            Bonus = 5_000m,
            TransportAllowance = 1_250.75m,
            OtherEarnings = 640m,
            MealAllowance = 8_000m,
            MealPayment = MealPayment.Cash,
            MealDays = 21,
            EmployerDiscount = EmployerDiscount.General,
            OtherDeductions = 1_000m,
        });

        bordro.GrossPay.Should().Be(Enum.GetValues<EarningKind>().Sum(kalem => bordro.Earnings[kalem]));
        bordro.NetPay.Should().Be(
            bordro.GrossPay - bordro.EmployeePremium - bordro.EmployeeUnemployment - bordro.IncomeTax - bordro.StampTax);
        bordro.AmountPayable.Should().Be(bordro.NetPay - 1_000m);
        bordro.EmployerCost.Should().Be(bordro.GrossPay + bordro.EmployerPremium + bordro.EmployerUnemployment);
    }

    [Theory]
    [InlineData(WorkerProfile.Unspecified, RefusalReason.InvalidInput)]
    [InlineData(WorkerProfile.Retired, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.ApprenticeOrIntern, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.PublicSector, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.DomesticWorker, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.Seafarer, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.ForeignScheme, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.Incentive, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.OtherTaxDeduction, RefusalReason.NotSupported)]
    [InlineData(WorkerProfile.CarriedPremiumBase, RefusalReason.NotSupported)]
    [InlineData((WorkerProfile)99, RefusalReason.InvalidInput)]
    public void StandartOlmayanCalisan_StandartSayilmazReddedilir(WorkerProfile profil, RefusalReason neden) =>
        Reddedilir(Girdi(50_000m) with { Profile = profil }, neden);

    public static TheoryData<string, PayrollInput, RefusalReason> Hesaplanamayanlar => new()
    {
        { "asgari ücretin altı", Girdi(33_029.99m), RefusalReason.InvalidInput },
        { "asgari netin altı", Girdi(28_075.49m) with { Basis = WageBasis.Net }, RefusalReason.InvalidInput },
        { "31 prim günü", Girdi(50_000m, 31), RefusalReason.InvalidInput },
        { "eksi gün", Girdi(50_000m, -1), RefusalReason.InvalidInput },
        { "yemek günü yok", Girdi(50_000m) with { MealAllowance = 100m, MealPayment = MealPayment.Cash }, RefusalReason.InvalidInput },
        { "yemek günü prim gününden çok", Girdi(50_000m, 20) with { MealAllowance = 100m, MealPayment = MealPayment.Cash, MealDays = 21 }, RefusalReason.InvalidInput },
        { "yemeğin ödenme biçimi seçilmemiş", Girdi(50_000m) with { MealAllowance = 100m, MealDays = 20 }, RefusalReason.InvalidInput },
        { "bilinmeyen yemek ödemesi", Girdi(50_000m) with { MealPayment = (MealPayment)9 }, RefusalReason.InvalidInput },
        { "günsüz ayda ödeme", Girdi(50_000m, 0) with { Bonus = 1_000m }, RefusalReason.NotSupported },
        { "tavanı aşan ikramiye", Girdi(290_000m) with { Bonus = 10_000m }, RefusalReason.PremiumCeilingExceeded },
        { "eksi tutar", Girdi(50_000m) with { Bonus = -1m }, RefusalReason.InvalidInput },
        { "kuruştan küçük tutar", Girdi(50_000.001m), RefusalReason.InvalidInput },
        { "neti aşan kesinti", Girdi(50_000m) with { OtherDeductions = 60_000m }, RefusalReason.InvalidInput },
        { "bilinmeyen seçim", Girdi(50_000m) with { Disability = (DisabilityDegree)9 }, RefusalReason.InvalidInput },
        { "geçersiz çalışılan gün", Girdi(50_000m) with { WorkedDays = 32 }, RefusalReason.InvalidInput },
        { "ayın ortası", Girdi(50_000m) with { Month = new DateOnly(2026, 11, 15) }, RefusalReason.InvalidInput },
    };

    [Theory]
    [MemberData(nameof(Hesaplanamayanlar))]
    public void HesaplanamayanGirdi_YaklasikDegerleHesaplanmaz(string neden, PayrollInput girdi, RefusalReason beklenen)
    {
        neden.Should().NotBeEmpty();
        Reddedilir(girdi, beklenen);
    }

    /// <summary>Ücretin kendisi tavanı aşarsa devreden bir şey yoktur, fazla çalışma da ücrettir.</summary>
    [Fact]
    public void TavaniAsanFazlaCalisma_Hesaplanir() =>
        Hesapla(Girdi(290_000m) with { OvertimeHours = 20m }).PremiumBase.Should().Be(297_270m);

    [Fact]
    public void GunsuzVeOdemesizAy_SifirBordrodur_IstisnaIlerlemez()
    {
        var bordro = Hesapla(Girdi(50_000m, 0) with { MinimumWageTaxBaseBefore = 28_075.50m });

        (bordro.GrossPay, bordro.NetPay, bordro.EmployerCost).Should().Be((0m, 0m, 0m));
        bordro.CumulativeMinimumWageTaxBase.Should().Be(28_075.50m);
    }

    [Fact]
    public void KayitlarinMetni_UcretYazmaz()
    {
        var girdi = Girdi(51_234m);

        girdi.ToString().Should().Be(nameof(PayrollInput));
        Hesapla(girdi).ToString().Should().Be(nameof(PayrollStatement));
    }

    private static void Reddedilir(PayrollInput girdi, RefusalReason neden)
    {
        var sonuc = Hesap.Calculate(girdi);

        sonuc.Statement.Should().BeNull();
        sonuc.Refusals.Should().ContainSingle().Which.Reason.Should().Be(neden);
    }
}
