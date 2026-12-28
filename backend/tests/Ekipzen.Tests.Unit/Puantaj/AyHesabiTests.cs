using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Puantaj;

/// <summary>Bir personelin ayının izinden, tatilden ve kayıttan hesaplanması. Kasım 2026: 30 gün, 5 pazar, tatil yok.</summary>
public sealed class AyHesabiTests
{
    private static readonly TimesheetMonth Kasim = new(2026, 11);
    private static readonly TimesheetMonth Ekim = new(2026, 10);
    private static readonly EmploymentPeriod SurenDonem = new(Tarih("2024-01-01"), null, 0, 0);

    /// <summary>Kabul ölçütü: hiçbir şey yazılmadan herkes tamdır.</summary>
    [Fact]
    public void KayitYoksa_AyTamdir()
    {
        var ay = Hesapla(Kasim);

        ay.Issues.Should().BeEmpty();
        ay.Totals.Should().BeEquivalentTo(new
        {
            PremiumDays = 30, WorkedDays = 21, MealDays = 21, MealDaysEntered = false, WeeklyRestDays = 9, OffDays = 0,
            HolidayDays = 0, AnnualLeaveDays = 0, OtherPaidLeaveDays = 0, MissingDays = 0, OvertimeMinutes = 0,
        });
        ay.Totals.MissingByReason.Should().BeEmpty();
    }

    /// <summary>Tam ay her zaman 30; eksik gün varsa ayın kendi gününden düşülür.</summary>
    [Theory]
    [InlineData(2026, 2, 0, 30)]
    [InlineData(2028, 2, 0, 30)]
    [InlineData(2026, 10, 0, 30)]
    [InlineData(2026, 2, 1, 27)]
    [InlineData(2028, 2, 1, 28)]
    [InlineData(2026, 11, 1, 29)]
    [InlineData(2026, 10, 1, 30)]
    [InlineData(2026, 10, 2, 29)]
    [InlineData(2026, 1, 8, 23)]
    [InlineData(2026, 2, 28, 0)]
    public void PrimGunu_AyinUzunlugunaGoreBulunur(int yil, int ay, int eksik, int beklenen)
    {
        var ayin = new TimesheetMonth(yil, ay);
        MonthEntry[] kayitlar = eksik == 0 ? [] : [Eksik(ayin.First, ayin.First.AddDays(eksik - 1))];

        Hesapla(ayin, kayitlar: kayitlar).Totals.PremiumDays.Should().Be(beklenen);
    }

    /// <summary>Kabul ölçütü: ay ortasında giren ve çıkan yalnız kendi günleriyle sayılır, dönen kişinin iki dönemi de.</summary>
    [Fact]
    public void AyIcindeGirisCikis_YalnizCalistigiDonemlerSayilir()
    {
        var giren = Hesapla(Kasim, donemler: [new(Tarih("2026-11-16"), null, 0, 0)]);
        (giren.Totals.PremiumDays, giren.Totals.WorkedDays, giren.Totals.MissingDays).Should().Be((15, 11, 0));
        giren.Days.Count(d => d.Kind == TimesheetDayKind.OutsideEmployment).Should().Be(15);

        var donen = Hesapla(Kasim, donemler:
        [
            new(Tarih("2024-01-01"), Tarih("2026-11-06"), 0, 0), new(Tarih("2026-11-23"), null, 2, 0),
        ]);
        (donen.Totals.PremiumDays, donen.Totals.WorkedDays).Should().Be((14, 11));

        Hesapla(Ekim, donemler: [new(Tarih("2026-10-02"), null, 0, 0)]).Totals.PremiumDays.Should().Be(30, "31 günlük ayın 30 günü");
        Hesapla(Ekim, donemler: [new(Tarih("2027-01-04"), null, 0, 0)]).Totals.PremiumDays.Should().Be(0);
    }

    /// <summary>Kabul ölçütü: cumartesi çalışan ile çalışmayan aynı ayda kendi günleriyle sayılır.</summary>
    [Theory]
    [InlineData(DayKind.Work, 25, 5, 0)]
    [InlineData(DayKind.WeeklyRest, 21, 9, 0)]
    [InlineData(DayKind.Off, 21, 5, 4)]
    public void CumartesiDuzeni_CalisilanGunuDegistirir_PrimiDegistirmez(DayKind cumartesi, int calisilan, int tatil, int bos)
    {
        var toplam = Hesapla(Kasim, duzenler: [Duzen(cumartesi)]).Totals;

        (toplam.WorkedDays, toplam.WeeklyRestDays, toplam.OffDays, toplam.PremiumDays).Should().Be((calisilan, tatil, bos, 30));
    }

    /// <summary>28 Ekim çarşamba arife, 29 Ekim perşembe tatil.</summary>
    [Fact]
    public void ResmiTatil_KendiligindenGorunur_ArifeCalisilanGundur()
    {
        var ay = Hesapla(Ekim);

        ay.Days[27].Should().BeEquivalentTo(new { Kind = TimesheetDayKind.HalfHoliday, IsWorked = true });
        ay.Days[28].Should().BeEquivalentTo(new { Kind = TimesheetDayKind.Holiday, IsWorked = false });
        ay.Days[28].Holiday!.Name.Should().Be("Cumhuriyet Bayramı");
        (ay.Totals.WorkedDays, ay.Totals.HolidayDays, ay.Totals.PremiumDays).Should().Be((21, 1, 30));

        var agustos = Hesapla(new(2026, 8));
        agustos.Days[29].Kind.Should().Be(TimesheetDayKind.WeeklyRest, "30 Ağustos 2026 pazar");
        agustos.Days[29].Holiday.Should().NotBeNull();
        agustos.Totals.HolidayDays.Should().Be(0);
    }

    /// <summary>Yıllık izin haftası: hafta tatili ve bayram izinden sayılmaz, arife ve boş cumartesi sayılır.</summary>
    [Fact]
    public void YillikIzin_TatilleriKaplamaz_PrimiDusurmez()
    {
        var izin = Izin("annual", "2026-10-26", "2026-11-01");

        Hesapla(Ekim, izinler: [izin]).Totals.Should().BeEquivalentTo(
            new { AnnualLeaveDays = 4, HolidayDays = 1, WorkedDays = 17, PremiumDays = 30, MissingDays = 0 });
        Hesapla(Ekim, [Duzen(DayKind.Off)], [izin]).Totals.AnnualLeaveDays.Should().Be(5, "boş cumartesi izinden sayılır");
    }

    /// <summary>Kabul ölçütü: rapor ve ücretsiz izin takvim günüyle, hafta tatili dahil, kendi nedeniyle eksik gündür.</summary>
    [Theory]
    [InlineData("sick", "İstirahat")]
    [InlineData("maternity", "İstirahat")]
    [InlineData("maternity_unpaid", "Ücretsiz doğum izni")]
    [InlineData("travel", "Ücretsiz yol izni")]
    [InlineData("unpaid", "Diğer ücretsiz izin")]
    public void UcretiOdenmeyenIzin_EksikGundur(string tur, string neden)
    {
        var toplam = Hesapla(Kasim, izinler: [Izin(tur, "2026-11-05", "2026-11-09")]).Totals;

        (toplam.PremiumDays, toplam.MissingDays, toplam.WorkedDays, toplam.WeeklyRestDays).Should().Be((25, 5, 18, 7));
        toplam.MissingByReason.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Reason = new { Name = neden }, Days = 5 });
    }

    [Fact]
    public void IsvereninOdedigiIzin_PrimiDusurmez()
    {
        var toplam = Hesapla(Kasim, izinler: [Izin("marriage", "2026-11-04", "2026-11-06")]).Totals;

        (toplam.PremiumDays, toplam.OtherPaidLeaveDays, toplam.WorkedDays, toplam.MealDays).Should().Be((30, 3, 18, 18));
    }

    [Fact]
    public void AyiAsanIzinVeKayit_YalnizAyinGunleriyleSayilir()
    {
        var toplam = Hesapla(Kasim, izinler: [Izin("sick", "2026-10-20", "2026-11-03")],
            kayitlar: [Eksik("2026-11-30", "2026-12-10")]).Totals;

        toplam.MissingByReason.Select(n => (n.Reason!.Code, n.Days)).Should().Equal(("sick", 3), ("absent", 1));
        toplam.PremiumDays.Should().Be(26);
    }

    /// <summary>Kabul ölçütü: her çalışma kendi toplamına gider; tatilde çalışılan gün çalışılan güne eklenir.</summary>
    [Fact]
    public void Calismalar_KendiToplaminaGider()
    {
        var ay = Hesapla(Ekim, kayitlar:
        [
            Calisma(TimesheetEntryKind.Overtime, "2026-10-05", 120), Calisma(TimesheetEntryKind.Overtime, "2026-10-06", 90),
            Calisma(TimesheetEntryKind.RestDayWork, "2026-10-11", 300), Calisma(TimesheetEntryKind.HolidayWork, "2026-10-29", 540),
        ]);

        ay.Totals.Should().BeEquivalentTo(new
        {
            OvertimeMinutes = 210, ExtraHoursMinutes = 0, RestDayWorkDays = 1, RestDayWorkMinutes = 300, HolidayWorkDays = 1,
            HolidayWorkMinutes = 540, WorkedDays = 23, MealDays = 23, PremiumDays = 30, WeeklyRestDays = 9, HolidayDays = 1,
        });
        ay.Issues.Should().BeEmpty();
    }

    /// <summary>Gerçek hayattan: puantajda 21 çalışılan gün varken 24 yemek günü yazılmış. Sayı durur, uyarı çıkar.</summary>
    [Theory]
    [InlineData(24, true)]
    [InlineData(21, false)]
    [InlineData(0, false)]
    public void YemekGunu_CalisilandanCoksa_Uyarir(int yemek, bool uyarir)
    {
        var ay = Hesapla(Kasim, kayitlar: [new(1, TimesheetEntryKind.MealDays, Kasim.First, Kasim.Last, MealDays: yemek)]);

        (ay.Totals.MealDays, ay.Totals.MealDaysEntered, ay.Totals.WorkedDays).Should().Be((yemek, true, 21));
        ay.Issues.Select(i => (i.Kind, i.IsUnclear)).Should().BeEquivalentTo(
            uyarir ? [(TimesheetIssueKind.MealDaysExceedWorkedDays, false)] : Array.Empty<(TimesheetIssueKind, bool)>());
    }

    /// <summary>Önce devamsızlık ve mesai yazılan güne sonradan rapor gelirse rapor sayılır, kayıt belirsiz diye gösterilir.</summary>
    [Fact]
    public void IzinleCakisanKayit_Sayilmaz_VeBildirilir()
    {
        var ay = Hesapla(Kasim, izinler: [Izin("sick", "2026-11-04", "2026-11-06")], kayitlar:
        [
            Eksik("2026-11-03", "2026-11-04", id: 1), Calisma(TimesheetEntryKind.Overtime, "2026-11-05", 60, id: 2),
        ]);

        ay.Totals.MissingByReason.Select(n => (n.Reason!.Code, n.Days)).Should().BeEquivalentTo([("absent", 1), ("sick", 3)]);
        ay.Totals.OvertimeMinutes.Should().Be(0);
        ay.Issues.Should().Equal(
            new TimesheetIssue(TimesheetIssueKind.EntryOverlapsLeave, Tarih("2026-11-04"), 1),
            new TimesheetIssue(TimesheetIssueKind.EntryOverlapsLeave, Tarih("2026-11-05"), 2));
        ay.Issues.Should().OnlyContain(i => i.IsUnclear);
    }

    [Fact]
    public void AyrilistanSonrayaKalanKayit_Sayilmaz_VeBildirilir()
    {
        var ay = Hesapla(Kasim, donemler: [new(Tarih("2024-01-01"), Tarih("2026-11-10"), 0, 0)],
            kayitlar: [Calisma(TimesheetEntryKind.Overtime, "2026-11-12", 60, id: 4), Eksik("2026-11-10", "2026-11-11", id: 5)]);

        (ay.Totals.OvertimeMinutes, ay.Totals.MissingDays, ay.Totals.PremiumDays).Should().Be((0, 1, 9));
        ay.Issues.Select(i => (i.Kind, i.EntryId)).Should().Equal(
            (TimesheetIssueKind.EntryOutsideEmployment, 5), (TimesheetIssueKind.EntryOutsideEmployment, 4));
    }

    [Fact]
    public void BekleyenIzin_GunuDegistirmez_BelirsizBirakir()
    {
        var ay = Hesapla(Kasim, izinler: [Izin("annual", "2026-10-30", "2026-11-03", bekliyor: true)]);

        ay.Totals.WorkedDays.Should().Be(21);
        ay.Issues.Should().Equal(new TimesheetIssue(TimesheetIssueKind.LeavePending, Kasim.First));
    }

    /// <summary>Eksik bilgi tam gün gibi gösterilmez: düzeni olmayan günde çalışılan gün, açılamayan izinde prim günü boştur.</summary>
    [Fact]
    public void BilinmeyenGun_ToplamaKatilmaz()
    {
        var duzensiz = Hesapla(Kasim, duzenler: [Duzen(DayKind.WeeklyRest, "2026-11-16")]);
        (duzensiz.Totals.WorkedDays, duzensiz.Totals.MealDays, duzensiz.Totals.PremiumDays).Should().Be((null, null, 30));
        duzensiz.Issues.Should().Equal(new TimesheetIssue(TimesheetIssueKind.WorkPatternMissing, Kasim.First));

        var okunamayan = Hesapla(Kasim, izinler: [new(Tarih("2026-11-03"), Tarih("2026-11-04"), null, IsPending: false)]);
        (okunamayan.Totals.WorkedDays, okunamayan.Totals.PremiumDays).Should().Be((null, null));
        okunamayan.Issues.Should().Equal(new TimesheetIssue(TimesheetIssueKind.LeaveUnreadable, Tarih("2026-11-03")));

        var nedensiz = Hesapla(Kasim, kayitlar: [Eksik("2026-11-03", "2026-11-03") with { Reason = null }]);
        (nedensiz.Totals.MissingDays, nedensiz.Totals.PremiumDays).Should().Be((1, 29));
        nedensiz.Issues.Should().ContainSingle().Which.Kind.Should().Be(TimesheetIssueKind.EntryUnreadable);
    }

    [Fact]
    public void DuzenSonradanDegisirse_HaftaTatiliCalismasiBildirilir()
    {
        var ay = Hesapla(Kasim, [Duzen(DayKind.Work)], kayitlar: [Calisma(TimesheetEntryKind.RestDayWork, "2026-11-07", 240, id: 3)]);

        ay.Issues.Should().Contain(new TimesheetIssue(TimesheetIssueKind.WorkDoesNotFitDay, Tarih("2026-11-07"), 3));
    }

    /// <summary>30 Ağustos 2026 pazar: hafta tatili sayılır, çalışması da öyle yazılmalı.</summary>
    [Fact]
    public void HaftaTatilineRastlayanBayramda_ResmiTatilCalismasiGuneUymaz()
    {
        var ay = Hesapla(new(2026, 8), kayitlar: [Calisma(TimesheetEntryKind.HolidayWork, "2026-08-30", 300, id: 6)]);

        ay.Issues.Should().Equal(new TimesheetIssue(TimesheetIssueKind.WorkDoesNotFitDay, Tarih("2026-08-30"), 6));
    }

    /// <summary>Tatil gününe yazılan fazla çalışma tatil çalışması olabilir; aşan kısım gerçekten fazla çalışma da olabilir.</summary>
    [Theory]
    [InlineData(TimesheetEntryKind.Overtime, "2026-10-11", TimesheetEntryKind.RestDayWork)]
    [InlineData(TimesheetEntryKind.ExtraHours, "2026-10-11", TimesheetEntryKind.RestDayWork)]
    [InlineData(TimesheetEntryKind.Overtime, "2026-10-29", TimesheetEntryKind.HolidayWork)]
    [InlineData(TimesheetEntryKind.Overtime, "2026-10-28", TimesheetEntryKind.HolidayWork)]
    public void TatilGununeFazlaCalisma_YalnizUyarir_TatilCalismasiDaYaziliysaUyarmaz(
        TimesheetEntryKind tur, string gun, TimesheetEntryKind tatilCalismasi)
    {
        WorkPattern[] duzen = [Duzen(DayKind.Off, dakika: 480)];
        var tek = Hesapla(Ekim, duzen, kayitlar: [Calisma(tur, gun, 120, id: 7)]);
        tek.Issues.Should().Equal(new TimesheetIssue(TimesheetIssueKind.OvertimeOnRestDay, Tarih(gun), 7));
        tek.Issues.Should().OnlyContain(i => !i.IsUnclear);
        (tek.Totals.OvertimeMinutes + tek.Totals.ExtraHoursMinutes).Should().Be(120);

        Hesapla(Ekim, duzen, kayitlar: [Calisma(tur, gun, 120, id: 7), Calisma(tatilCalismasi, gun, 240, id: 8)])
            .Issues.Should().BeEmpty();
        Hesapla(Ekim, duzen, kayitlar: [Calisma(TimesheetEntryKind.Overtime, "2026-10-10", 120)])
            .Issues.Should().BeEmpty("boş cumartesi hafta tatili değildir");
    }

    /// <summary>Tatilin karşılığı gündür: aşan saat fazla çalışma olarak yazılmadıysa ayrı sayılır. Arifenin yarısı tatildir.</summary>
    [Theory]
    [InlineData(TimesheetEntryKind.RestDayWork, "2026-10-11", 450, 0, 0)]
    [InlineData(TimesheetEntryKind.RestDayWork, "2026-10-11", 600, 0, 150)]
    [InlineData(TimesheetEntryKind.RestDayWork, "2026-10-11", 600, 90, 60)]
    [InlineData(TimesheetEntryKind.RestDayWork, "2026-10-11", 600, 180, 0)]
    [InlineData(TimesheetEntryKind.HolidayWork, "2026-10-29", 540, 0, 0)]
    [InlineData(TimesheetEntryKind.HolidayWork, "2026-10-29", 570, 0, 30)]
    [InlineData(TimesheetEntryKind.HolidayWork, "2026-10-28", 270, 0, 0)]
    [InlineData(TimesheetEntryKind.HolidayWork, "2026-10-28", 300, 0, 30)]
    public void TatilCalismasininGunuAsanKismi_Bulunur(TimesheetEntryKind tur, string gun, int dakika, int mesai, int asan)
    {
        MonthEntry[] kayitlar = [Calisma(tur, gun, dakika), .. mesai == 0 ? [] : new[] { Calisma(TimesheetEntryKind.Overtime, gun, mesai) }];

        var toplam = Hesapla(Ekim, kayitlar: kayitlar).Totals;

        toplam.RestWorkExcessMinutes.Should().Be(asan);
        toplam.HolidayWorkHalfDays.Should().Be(gun == "2026-10-28" ? 1 : 0);
    }

    /// <summary>Hesabın saat ücreti denetimi için: ayın çalışılan son günündeki düzenin haftası.</summary>
    [Fact]
    public void HaftalikSure_AyinCalisilanSonGunundenOkunur()
    {
        WorkPattern[] duzenler = [Duzen(DayKind.Off), Duzen(DayKind.Off, "2026-11-16", 480)];

        Hesapla(Kasim, duzenler).Totals.WeeklyMinutes.Should().Be(2400);
        Hesapla(Kasim, duzenler, donemler: [new(Tarih("2024-01-01"), Tarih("2026-11-13"), 0, 0)]).Totals.WeeklyMinutes.Should().Be(2700);
        Hesapla(Kasim, [Duzen(DayKind.Off, "2026-12-01")]).Totals.WeeklyMinutes.Should().BeNull();
    }

    /// <summary>40 saatlik haftada 45 saate kadar beş saat fazla süreli çalışma olur; gerisi fazla çalışmadır.</summary>
    [Fact]
    public void FazlaSureliCalisma_HaftaninButunKayitlariylaOlculur()
    {
        WorkPattern[] kirkSaat = [Duzen(DayKind.Off, dakika: 480)];
        MonthEntry[] Hafta(int ilkGun, int gunSayisi) =>
            [.. Enumerable.Range(0, gunSayisi).Select(i => Calisma(TimesheetEntryKind.ExtraHours, $"2026-11-{ilkGun + i:00}", 60, id: ilkGun + i))];

        Hesapla(Kasim, kirkSaat, kayitlar: Hafta(9, 5)).Issues.Should().BeEmpty("tam 45 saat");
        Hesapla(Kasim, kirkSaat, kayitlar: [.. Hafta(9, 5), .. Hafta(16, 5)]).Issues.Should().BeEmpty("haftalar ayrı ölçülür");
        Hesapla(Kasim, kirkSaat, kayitlar: [.. Hafta(9, 5), Calisma(TimesheetEntryKind.ExtraHours, "2026-11-14", 30, id: 14)])
            .Issues.Should().Equal(new TimesheetIssue(TimesheetIssueKind.ExtraHoursAboveWeeklyLimit, Tarih("2026-11-14"), 14));
    }

    /// <summary>Neden ve izin türü sağlık ya da ceza bilgisi taşıyabilir; kayıt metne çevrilince görünmez.</summary>
    [Fact]
    public void NedenTasiyanKayitlar_MetneCevrilinceDegerYazmaz()
    {
        var neden = MissingReasonCatalog.Find("detention")!;
        var ay = Hesapla(Kasim, izinler: [Izin("sick", "2026-11-04", "2026-11-04")],
            kayitlar: [Eksik("2026-11-03", "2026-11-03") with { Reason = neden }]);
        TimesheetDayDto gun = new(Tarih("2026-11-03"), TimesheetDayKind.Missing, null, "sick", neden.Name, 0);
        object[] kayitlar =
        [
            neden, ay.Days[2], ay.Days[3], ay.Totals, ay.Totals.MissingByReason[0], Izin("sick", "2026-11-04", "2026-11-04"),
            Eksik("2026-11-03", "2026-11-03") with { Reason = neden }, gun,
            new TimesheetRowDto(1, "Ayşe", "Yılmaz", [gun], ay.Totals, []),
            new EmployeeTimesheetDto(1, "Ayşe", "Yılmaz", [gun], ay.Totals, [], [], []),
        ];

        kayitlar.Select(k => k.ToString()).Should().OnlyContain(m => !m!.Contains(neden.Name) && !m.Contains(neden.Code) && !m.Contains("sick") && !m.Contains('{'));
    }

    [Fact]
    public void KismiSureli_PrimGunuHesaplanmaz_UyariCikar()
    {
        var ay = EmployeeMonth.Calculate(Kasim, new([SurenDonem with { IsPartTime = true }], Takvim(Duzen(DayKind.Off)), [], []));

        (ay.Totals.PremiumDays, ay.Totals.WorkedDays).Should().Be((null, 21));
        ay.Issues.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Kind = TimesheetIssueKind.PartTimePremiumDays, IsUnclear = false });
    }

    /// <summary>Yasal sınırlar yalnız uyarır: günde 11 saat, yılda 270 saat, fazla süreli çalışmada haftada 45 saat.</summary>
    [Fact]
    public void YasalSinirAsilirsa_YalnizUyarir()
    {
        Sorunlar(120).Should().BeEmpty("9 + 2 saat sınırın içinde");
        Sorunlar(150).Should().Equal((TimesheetIssueKind.DailyLimitExceeded, false));
        Sorunlar(60, oncekiAylar: 269 * 60).Should().BeEmpty("tam 270 saat");
        Sorunlar(90, oncekiAylar: 269 * 60).Should().Equal((TimesheetIssueKind.YearlyOvertimeExceeded, false));

        var fazlaSureli = Calisma(TimesheetEntryKind.ExtraHours, "2026-11-05", 60);
        Hesapla(Kasim, kayitlar: [fazlaSureli]).Issues.Select(i => i.Kind).Should().Equal(TimesheetIssueKind.ExtraHoursAboveWeeklyLimit);
        var kisaHafta = Hesapla(Kasim, [Duzen(DayKind.Off, dakika: 480)], kayitlar: [fazlaSureli]);
        kisaHafta.Issues.Should().BeEmpty("haftası 40 saat");
        kisaHafta.Totals.ExtraHoursMinutes.Should().Be(60);
    }

    /// <summary>Arifede düzenin yarısı sayılır; yıllık sınır yalnız mesai yazılan ayda, hafta pazartesiden sayılır.</summary>
    [Fact]
    public void SinirUyarilari_KendiGununeVeHaftasinaBakar()
    {
        Hesapla(Ekim, kayitlar: [Calisma(TimesheetEntryKind.HolidayWork, "2026-10-28", 390)]).Issues.Should().BeEmpty("4,5 + 6,5 saat");
        EmployeeMonth.Calculate(Kasim, new([SurenDonem], Takvim(Duzen(DayKind.Off)), [], [], EarlierOvertimeMinutes: 300 * 60))
            .Issues.Should().BeEmpty("bu ay fazla çalışma yok");

        var duzenDegisen = Hesapla(Kasim, [Duzen(DayKind.Off, dakika: 528), Duzen(DayKind.Off, "2026-11-09")],
            kayitlar: [Calisma(TimesheetEntryKind.ExtraHours, "2026-11-06", 60)]);
        duzenDegisen.Issues.Should().BeEmpty("o hafta 44 + 1 saat");
    }

    [Fact]
    public void Nedenler_BirbirindenAyridir_UcretsizIzinTurlerininHepsininNedeniVar()
    {
        MissingReasonCatalog.Enterable.Select(n => n.Code).Should().OnlyHaveUniqueItems();
        MissingReasonCatalog.Enterable.Select(n => n.Name).Should().OnlyHaveUniqueItems();
        LeaveCatalog.Types.Where(t => MissingReasonCatalog.Of(t) is null).Should().OnlyContain(t => t.Pay == LeavePay.Employer)
            .And.HaveCount(LeaveCatalog.Types.Count(t => t.Pay == LeavePay.Employer));
    }

    private static IEnumerable<(TimesheetIssueKind, bool)> Sorunlar(int mesai, int oncekiAylar = 0) =>
        EmployeeMonth.Calculate(Kasim, new(
            [SurenDonem], Takvim(Duzen(DayKind.WeeklyRest)), [], [Calisma(TimesheetEntryKind.Overtime, "2026-11-05", mesai)],
            EarlierOvertimeMinutes: oncekiAylar)).Issues.Select(i => (i.Kind, i.IsUnclear));

    private static EmployeeMonth Hesapla(
        TimesheetMonth ay, WorkPattern[]? duzenler = null, MonthLeave[]? izinler = null, MonthEntry[]? kayitlar = null,
        EmploymentPeriod[]? donemler = null) =>
        EmployeeMonth.Calculate(ay, new(
            donemler ?? [SurenDonem], Takvim(duzenler ?? [Duzen(DayKind.WeeklyRest)]), izinler ?? [], kayitlar ?? []));

    private static WorkSchedule Takvim(params WorkPattern[] duzenler) => new(duzenler, employeeId: 1);

    /// <summary>Hafta içi verilen süre, pazar hafta tatili.</summary>
    private static WorkPattern Duzen(DayKind cumartesi, string baslangic = "2020-01-01", int dakika = 540)
    {
        var duzen = new WorkPattern { EffectiveFrom = Tarih(baslangic), CreatedAtUtc = DateTime.UnixEpoch, CreatedByUserId = "deneme" };
        foreach (var gun in Enum.GetValues<DayOfWeek>())
        {
            var tur = gun switch { DayOfWeek.Saturday => cumartesi, DayOfWeek.Sunday => DayKind.WeeklyRest, _ => DayKind.Work };
            duzen.SetDay(gun, tur, tur != DayKind.Work ? 0 : gun == DayOfWeek.Saturday ? 300 : dakika);
        }

        return duzen;
    }

    private static MonthLeave Izin(string tur, string ilk, string son, bool bekliyor = false) =>
        new(Tarih(ilk), Tarih(son), LeaveCatalog.Find(tur)!, bekliyor);

    private static MonthEntry Eksik(string ilk, string son, int id = 1) => Eksik(Tarih(ilk), Tarih(son), id);

    private static MonthEntry Eksik(DateOnly ilk, DateOnly son, int id = 1) =>
        new(id, TimesheetEntryKind.Absence, ilk, son, Reason: MissingReasonCatalog.Find("absent"));

    private static MonthEntry Calisma(TimesheetEntryKind tur, string gun, int dakika, int id = 1) =>
        new(id, tur, Tarih(gun), Tarih(gun), dakika);

    private static DateOnly Tarih(string gun) => DateOnly.ParseExact(gun, "yyyy-MM-dd");
}
