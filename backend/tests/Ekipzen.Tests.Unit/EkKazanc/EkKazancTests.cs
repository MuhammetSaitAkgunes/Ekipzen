using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Tests.Unit.Bordro;
using FluentAssertions;
using static Ekipzen.Tests.Unit.EkKazanc.HesapOrnegi;

namespace Ekipzen.Tests.Unit.EkKazanc;

/// <summary>Puantaj toplamından ek kazanç. 45.000 lirada saat ücreti 200, günlük ücret 1.500 lira.</summary>
public sealed class EkKazancTests
{
    private static readonly TimesheetTotals DoluAy = BosAy with
    {
        OvertimeMinutes = 630, ExtraHoursMinutes = 240, RestDayWorkDays = 2, HolidayWorkDays = 2, HolidayWorkHalfDays = 1,
    };

    [Fact]
    public void KanunaGore_HerKaleminTutari()
    {
        var hesap = ExtraPay.Calculate(DoluAy, PayRates.Statutory(Kasim), Ucret);

        Satirlar(hesap).Should().Equal(
            (PayItem.Overtime, 10.5m, 1.5m, 3_150m),
            (PayItem.ExtraHours, 4m, 1.25m, 1_000m),
            (PayItem.RestDayWork, 2m, 1.5m, 4_500m),
            (PayItem.HolidayWork, 1.5m, 1m, 2_250m));
        hesap.Total.Should().Be(10_900m);
        hesap.Notices.Should().BeEmpty();
    }

    /// <summary>Kabul ölçütü: aynı puantaj, firmanın ve kişinin değeriyle.</summary>
    [Fact]
    public void FirmaVeKisiKurali_TutariVeKaynagiDegistirir()
    {
        var hesap = ExtraPay.Calculate(DoluAy, Oranlar(
            Kural(Kasim, null, (PayItem.Overtime, 2m), (PayItem.DailyMeal, 250.50m)),
            Kural(Kasim, Kisi, (PayItem.HolidayWork, 2m), (PayItem.MonthlyHours, 200m))), Ucret);

        Satirlar(hesap).Should().Equal(
            (PayItem.Overtime, 10.5m, 2m, 4_725m),
            (PayItem.ExtraHours, 4m, 1.25m, 1_125m),
            (PayItem.RestDayWork, 2m, 1.5m, 4_500m),
            (PayItem.HolidayWork, 1.5m, 2m, 4_500m),
            (PayItem.DailyMeal, 21m, 250.50m, 5_260.50m));
        hesap.Lines.Select(s => s.Rate.Source).Should().Equal(
            PayRateSource.Company, PayRateSource.Law, PayRateSource.Law, PayRateSource.Employee, PayRateSource.Company);
        hesap.Total.Should().Be(20_110.50m);
    }

    [Fact]
    public void KarsiligiOlmayanKalem_SatirAcmaz()
    {
        var hesap = ExtraPay.Calculate(BosAy, Oranlar(Kural(Kasim, Kisi, (PayItem.DailyMeal, 0m))), null);

        hesap.Lines.Should().BeEmpty("sıfır, kişiye yemek ödenmediği demektir");
        (hesap.Total, ExtraPay.UsesHourlyWage(hesap.Lines)).Should().Be((0m, false));
        hesap.Notices.Should().BeEmpty("ücret gerekmeyen ayda eksikliği söylenmez");
    }

    /// <summary>Kabul ölçütü: ücreti olmayanda tutar uydurulmaz; oran ve miktar yine görünür.</summary>
    [Theory]
    [InlineData(false, PayNotice.WageMissing)]
    [InlineData(true, PayNotice.WageUnreadable)]
    public void UcretYoksa_TutarVeToplamBos_NedeniSoylenir(bool okunamiyor, PayNotice beklenen)
    {
        var hesap = ExtraPay.Calculate(
            BosAy with { OvertimeMinutes = 60 }, Oranlar(Kural(Kasim, null, (PayItem.DailyMeal, 100m))), null, okunamiyor);

        Satirlar(hesap).Should().Equal((PayItem.Overtime, 1m, 1.5m, null), (PayItem.DailyMeal, 21m, 100m, 2_100m));
        hesap.Total.Should().BeNull("eksik toplam tam sanılırdı");
        hesap.Notices.Should().Equal(beklenen);
    }

    /// <summary>Yarım zamanlının aylık ücretini 225 saate bölmek saat ücretini olduğundan düşük gösterirdi.</summary>
    [Fact]
    public void KismiSurelide_AylikSaatYazilmadan_SaatlikKalemHesaplanmaz()
    {
        var ay = BosAy with { IsPartTime = true, WeeklyMinutes = 20 * 60, OvertimeMinutes = 60, RestDayWorkDays = 1 };

        var eksik = ExtraPay.Calculate(ay, PayRates.Statutory(Kasim), Ucret);
        eksik.Lines.Select(s => s.Amount).Should().Equal(null, 2_250m);
        eksik.Notices.Should().Equal(PayNotice.PartTimeHoursMissing);

        var tam = ExtraPay.Calculate(ay, Oranlar(Kural(Kasim, Kisi, (PayItem.MonthlyHours, 100m))), Ucret);
        tam.Lines.Select(s => s.Amount).Should().Equal(675m, 2_250m);
        tam.Notices.Should().BeEmpty();

        ExtraPay.Calculate(ay with { WeeklyMinutes = null }, Oranlar(Kural(Kasim, Kisi, (PayItem.MonthlyHours, 100m))), Ucret)
            .Notices.Should().Equal([PayNotice.PartTimeHoursMissing], "düzeni bilinmeyende doğru olduğu anlaşılamaz");
    }

    /// <summary>40 saatlik haftanın karşılığı 200 saattir; 225'e bölmek yaygındır, bu yüzden yalnız uyarır.</summary>
    [Theory]
    [InlineData(45, 225, false)]
    [InlineData(40, 225, true)]
    [InlineData(40, 200, false)]
    [InlineData(40, 201, true)]
    public void KisaHaftada_BolenBuyukse_HesaplarVeUyarir(int haftalikSaat, decimal aylikSaat, bool uyarir)
    {
        var hesap = ExtraPay.Calculate(
            BosAy with { WeeklyMinutes = haftalikSaat * 60, ExtraHoursMinutes = 60 },
            Oranlar(Kural(Kasim, null, (PayItem.MonthlyHours, aylikSaat))), Ucret);

        hesap.Total.Should().Be(decimal.Round(45_000m * 1.25m / aylikSaat, 2, MidpointRounding.AwayFromZero));
        hesap.Notices.Should().Equal(uyarir ? [PayNotice.MonthlyHoursAboveSchedule] : []);
    }

    /// <summary>Gereğinden küçük saat, saat ücretini katlar: 225 yerine 22 ya da kısmi süreliyken yazılıp kalmış 100.</summary>
    [Theory]
    [InlineData(45, false, 200, false)]
    [InlineData(45, false, 187.5, false)]
    [InlineData(45, false, 180, false)]
    [InlineData(45, false, 179.99, true)]
    [InlineData(45, false, 100, true)]
    [InlineData(20, true, 100, false)]
    [InlineData(20, true, 80, false)]
    [InlineData(20, true, 60, true)]
    public void AylikSaatDuzeneGoreCokKucukse_HesaplarVeUyarir(int haftalikSaat, bool kismi, decimal aylikSaat, bool uyarir)
    {
        var hesap = ExtraPay.Calculate(
            BosAy with { WeeklyMinutes = haftalikSaat * 60, IsPartTime = kismi, OvertimeMinutes = 60 },
            Oranlar(Kural(Kasim, Kisi, (PayItem.MonthlyHours, aylikSaat))), Ucret);

        hesap.Total.Should().Be(decimal.Round(45_000m * 1.5m / aylikSaat, 2, MidpointRounding.AwayFromZero));
        hesap.Notices.Should().Equal(uyarir ? [PayNotice.MonthlyHoursBelowSchedule] : []);
    }

    /// <summary>İşe giriş tarihi düzelince ya da kişi yeniden işe alınınca eski kural sayılmaz; bu sessiz kalmamalı.</summary>
    [Fact]
    public void KisininKuraliDonemOncesindeKaldiysa_Soylenir()
    {
        EmploymentPeriod[] donemler = [new(new(2024, 1, 15), new(2026, 10, 30), 0, 0), new(new(2026, 11, 2), null, 0, 0)];
        PayNotice[] Uyarilar(params PayRule[] kurallar) =>
            [.. ExtraPay.Calculate(BosAy, Oranlar(Kasim, donemler, kurallar), Ucret).Notices];
        var eski = Kural(Kasim.AddMonths(-1), Kisi, (PayItem.Overtime, 2m));

        Uyarilar(eski).Should().Equal(PayNotice.EmployeeRuleLapsed);
        Uyarilar(eski, Kural(Kasim, Kisi)).Should().BeEmpty("yeni dönemin kuralı yazılmış");
        Uyarilar(Kural(Kasim.AddMonths(-1), Kisi)).Should().BeEmpty("boş kuralın sayılmaması bir şey değiştirmez");
        Uyarilar(Kural(Kasim.AddMonths(-1), null, (PayItem.Overtime, 2m))).Should().BeEmpty("firmanın kuralı sürer");
    }

    [Fact]
    public void BelirsizMiktar_NedeniyleGelir()
    {
        var hesap = ExtraPay.Calculate(
            BosAy with { MealDays = null, HolidayWorkDays = 1, RestWorkExcessMinutes = 90, WeeklyMinutes = null, OvertimeMinutes = 60 },
            Oranlar(Kural(Kasim, null, (PayItem.DailyMeal, 100m))), Ucret);

        Satirlar(hesap).Should().Equal(
            (PayItem.Overtime, 1m, 1.5m, 300m), (PayItem.HolidayWork, 1m, 1m, 1_500m), (PayItem.DailyMeal, null, 100m, null));
        hesap.Total.Should().BeNull();
        hesap.Notices.Should().Equal(PayNotice.RestWorkBeyondDay, PayNotice.MealDaysUnknown);
    }

    /// <summary>Kabul ölçütü: bordro aynı oranla aynı tutarı bulur; formül tek yerdedir.</summary>
    [Fact]
    public void Bordro_AyniKuralla_AyniTutarlariBulur()
    {
        var oranlar = Oranlar(Kural(Kasim, null, (PayItem.Overtime, 2m)), Kural(Kasim, Kisi, (PayItem.RestDayWork, 1.75m), (PayItem.MonthlyHours, 187.5m)));
        var ucret = new WageTerms(61_234.57m, WageBasis.Gross);
        var puantaj = ExtraPay.Calculate(DoluAy, oranlar, ucret);

        var bordro = BordroOrnegi.Hesapla(BordroOrnegi.Girdi(ucret.Amount) with
        {
            Rates = oranlar, OvertimeHours = 10.5m, ExtraHours = 4m, RestDayWorkDays = 2m, HolidayWorkDays = 1.5m,
        });

        EarningKind[] kalemler = [EarningKind.Overtime, EarningKind.ExtraHours, EarningKind.RestDayWork, EarningKind.HolidayWork];
        kalemler.Select(k => (decimal?)bordro.Earnings[k]).Should().Equal(puantaj.Lines.Select(s => s.Amount));
        bordro.GrossPay.Should().Be(ucret.Amount + puantaj.Total);
    }

    /// <summary>Kural verilmeyen bordro bugünkü gibi kanunu uygular.</summary>
    [Fact]
    public void BordrodaKuralVerilmezse_KanunUygulanir()
    {
        var girdi = BordroOrnegi.Girdi(45_000m) with { OvertimeHours = 10m, HolidayWorkDays = 1m };

        BordroOrnegi.Hesapla(girdi).Should().BeEquivalentTo(BordroOrnegi.Hesapla(girdi with { Rates = PayRates.Statutory(Kasim) }));
        BordroOrnegi.Hesapla(girdi).GrossPay.Should().Be(49_500m);
    }

    /// <summary>Tatil çalışması ücrettir: tavanı aşınca sonraki aya devretmez, bordro hesaplanır. Net ücrette de brütleştirilir.</summary>
    [Fact]
    public void BordrodaTatilCalismasi_UcretSayilir()
    {
        var tavanUstu = BordroOrnegi.Girdi(290_000m) with { RestDayWorkDays = 1m, ExtraHours = 5m, HolidayWorkDays = 1m };
        BordroOrnegi.Hesapla(tavanUstu).PremiumBase.Should().Be(297_270m);

        var net = BordroOrnegi.Hesapla(BordroOrnegi.Girdi(45_000m) with { Basis = WageBasis.Net, RestDayWorkDays = 1m });
        net.NetPay.Should().Be(47_250m);
        net.Earnings[EarningKind.RestDayWork].Should().BeGreaterThan(2_250m);

        BordroOrnegi.Hesap.Calculate(BordroOrnegi.Girdi(45_000m) with { RestDayWorkDays = -1m }).Refusals
            .Should().ContainSingle().Which.Reason.Should().Be(RefusalReason.InvalidInput);
        BordroOrnegi.Hesap.Calculate(BordroOrnegi.Girdi(45_000m, 0) with { HolidayWorkDays = 1m }).IsCalculated
            .Should().BeFalse("prim günü olmayan ayda ödeme var");
    }

    [Fact]
    public void UcretTasiyanKayitlar_MetneCevrilinceDegerYazmaz()
    {
        var hesap = ExtraPay.Calculate(DoluAy, PayRates.Statutory(Kasim), Ucret);
        object[] kayitlar =
        [
            Ucret, hesap.Lines[0], new WageDto(Kasim, [1], true, 45_000m, WageBasis.Gross),
            new PeriodPayDto(Kasim, null, Ucret, null, hesap.Lines, hesap.Total, []),
            new SaveWageCommand(Kisi, Kasim, null, 45_000m, WageBasis.Gross),
        ];

        kayitlar.Select(k => k.ToString()).Should().OnlyContain(metin => !metin!.Contains('{') && !metin.Contains("45"));
    }

    private static IEnumerable<(PayItem, decimal?, decimal, decimal?)> Satirlar(ExtraPay hesap) =>
        hesap.Lines.Select(s => (s.Rate.Item, s.Quantity, s.Rate.Value, s.Amount));
}
