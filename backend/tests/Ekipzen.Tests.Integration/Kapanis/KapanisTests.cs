using System.Net;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.EkKazanc.Hesaplar;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Kapanis.Kapanislar;
using static Ekipzen.Tests.Integration.Puantaj.Puantajlar;

namespace Ekipzen.Tests.Integration.Kapanis;

/// <summary>Ayın kontrol listesi, kapatılması, donmuş kaydı ve geri açılması; gerçek SQL Server ve gerçek erişim kapısıyla.</summary>
public sealed class KapanisTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    /// <summary>Kabul ölçütü: kararsız izin ve hesaplanamayan kişi engeller; eksik ücret, sigorta ve belge yalnız uyarır.</summary>
    [Fact]
    public async Task KontrolListesi_EngelleyeniVeUyariyiAyirir_EngelVarkenKapanmaz()
    {
        var ayse = await HazirAsync(fikstur);
        var izin = await ayse.Izin.GirAsync(IzinKarti("2026-11-03", "2026-11-04"));
        var burak = Yeni(ayse, await ayse.Izin.PersonelEkleAsync("2026-11-16", "Burak"));
        await burak.CikisYazAsync("2026-11-27", neden: null);

        var liste = await ayse.AyAsync();

        (liste.State, liste.People, liste.Fingerprint).Should().Be((MonthState.Open, 2, null));
        liste.Items.Select(s => (s.Person!.FirstName, s.Issue, s.Gap, s.IsBlocker)).Should().BeEquivalentTo<(string, TimesheetIssueKind?, ClosingGap?, bool)>(
        [
            ("Ayşe", TimesheetIssueKind.LeavePending, null, true),
            ("Ayşe", null, ClosingGap.RequiredDocuments, false),
            ("Burak", null, ClosingGap.WageMissing, false),
            ("Burak", null, ClosingGap.InsuranceMissing, false),
            ("Burak", null, ClosingGap.TerminationReasonMissing, false),
            ("Burak", null, ClosingGap.RequiredDocuments, false),
        ]);
        liste.Items[0].IsBlocker.Should().BeTrue("engelleyenler önce gelir");
        liste.Movements.Should().ContainSingle().Which.Should().Be(
            new MovementDto(new(burak.Izin.Personel, "Burak", "Yılmaz"), Tarih("2026-11-16"), Tarih("2026-11-27")));
        await ReddedilirAsync(ayse.KapatDeneAsync(), HttpStatusCode.Conflict, "closing_blocked");

        await ayse.Izin.OnaylaAsync(izin, avans: true);
        await TestSunucusu.CalistirAsync(ayse.Veritabani, "UPDATE EmployeeWages SET AmountProtected = N'bozuk'");
        (await ayse.AyAsync()).Items.Where(s => s.IsBlocker).Select(s => s.Gap).Should().Equal(ClosingGap.WageUnreadable);
        await ReddedilirAsync(ayse.KapatDeneAsync(), HttpStatusCode.Conflict, "closing_blocked");

        await TamamAsync(ayse.Hesap.UcretYazAsync("2025-01", 45_000m, surum: (await ayse.Hesap.UcretlerAsync()).Single().Version));
        await ayse.KapatAsync();
        (await ayse.AyAsync()).Should().BeEquivalentTo(new { State = MonthState.Closed, People = 2, Fingerprint = (string?)null });
    }

    /// <summary>Kabul ölçütü: bitmemiş ay kapatılamaz. Son gün de ayın içindedir.</summary>
    [Fact]
    public async Task BitmemisVeBosAy_Kapatilamaz()
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<TimeProvider>(new Saat("2026-11-30T20:59:00Z")));
        var ayse = (await HazirAsync(fikstur, "2026-02-02")).Uygulamada(uygulama);

        (await ayse.AyAsync()).Should().BeEquivalentTo(new { State = MonthState.NotFinished, Fingerprint = (string?)null });
        await ReddedilirAsync(ayse.KapatDeneAsync(), HttpStatusCode.Conflict, "closing_blocked");
        (await ayse.YilAsync()).Select(a => a.State).Should().Equal(
            [.. Enumerable.Repeat(MonthState.Open, 10), MonthState.NotFinished, MonthState.NotFinished]);

        await using var ertesiGun = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<TimeProvider>(new Saat("2026-11-30T21:00:00Z")));
        await ayse.Uygulamada(ertesiGun).KapatAsync();

        (await ayse.AyAsync("2026-01")).Items.Should().ContainSingle().Which.Gap.Should().Be(ClosingGap.NobodyWorked);
        await ReddedilirAsync(ayse.KapatDeneAsync("2026-01"), HttpStatusCode.Conflict, "closing_blocked");
        (await ayse.AyDeneAsync("2032-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ayse.Puantaj.GonderAsync(HttpMethod.Get, $"{ayse.Puantaj.FirmaAdresi}/ay-kapanislari/2026-11-02")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Kabul ölçütü: müşavir listeyi ve durumu görür, firma adına onaylayamaz; gerekçeyle geri açar. Açan, zamanı ve nedeni
    /// kalır, onay düşer ve ay yeniden onaylanınca önceki kapanış iz olarak durur.
    /// </summary>
    [Fact]
    public async Task Musavir_GorurAmaKapatamaz_GeriAcincaOnayDuserVeGecmisKalir()
    {
        var yetkili = await HazirAsync(fikstur);
        var musavir = await yetkili.MusavirAsync();
        var liste = await musavir.AyAsync();
        liste.Should().BeEquivalentTo(await yetkili.AyAsync());
        await ReddedilirAsync(musavir.KapatDeneAsync(ozet: liste.Fingerprint), HttpStatusCode.Forbidden, "company_admin_required");
        var ilk = await yetkili.KapatAsync();
        (await musavir.YilAsync())[10].Should().BeEquivalentTo(new { Month = 11, State = MonthState.Closed });

        foreach (var bos in new[] { null, " ", "" })
        {
            (await musavir.GeriAcDeneAsync(ilk, bos)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        await TamamAsync(musavir.GeriAcDeneAsync(ilk, "  Rapor   geç geldi "));
        await TamamAsync(musavir.GeriAcDeneAsync(ilk, "Rapor geç geldi"));
        await ReddedilirAsync(yetkili.GeriAcDeneAsync(ilk), HttpStatusCode.Conflict, "record_changed");
        await ReddedilirAsync(yetkili.GeriAcDeneAsync(ilk + 1), HttpStatusCode.NotFound);

        var acik = await yetkili.AyAsync();
        acik.State.Should().Be(MonthState.Reopened);
        (await yetkili.YilAsync())[10].Should().Be(new MonthStateDto(11, MonthState.Reopened, null, null));
        var gecmis = acik.History.Should().ContainSingle().Which;
        gecmis.Reopening.Should().BeEquivalentTo(new { Role = AccessRole.Advisor, Reason = "Rapor geç geldi" });
        gecmis.Reopening!.AtUtc.Kind.Should().Be(DateTimeKind.Utc);
        gecmis.Reopening.By.Should().NotBeEmpty();

        var ikinci = await yetkili.KapatAsync();
        await TamamAsync(yetkili.GeriAcDeneAsync(ikinci));
        await yetkili.KapatAsync();
        (await yetkili.AyAsync()).History.Select(k => (k.Id == ilk, k.Reopening?.Role)).Should().Equal(
            (false, null), (false, AccessRole.CompanyAdmin), (true, AccessRole.Advisor));
        (await TestSunucusu.OkuAsync<int>(yetkili.Veritabani, "SELECT COUNT(*) FROM ClosedEmployees")).Should().Be(3, "önceki donmuş kayıtlar durur");
    }

    /// <summary>Kabul ölçütü: donmuş kayıt ve geri açma izi, uygulamayı atlayan bir yazmayla da silinemez ve değişmez.</summary>
    [Fact]
    public async Task DonmusKayitVeIz_VeritabanindaDaDegismez()
    {
        var ayse = await HazirAsync(fikstur);
        await ayse.GeriAcAsync(await ayse.KapatAsync());
        await ayse.KapatAsync();

        foreach (var sql in new[]
        {
            "UPDATE ClosedEmployees SET RecordProtected = N'x'", "DELETE ClosedEmployees",
            "UPDATE MonthClosings SET ReopenedAtUtc = NULL, ReopenedByUserId = NULL, ReopenedByName = NULL, ReopenedByRole = NULL, ReopenReasonProtected = NULL WHERE ReopenedAtUtc IS NOT NULL",
            "UPDATE MonthClosings SET ReopenedByName = N'Başkası' WHERE ReopenedAtUtc IS NOT NULL",
            "UPDATE MonthClosings SET ClosedByName = N'Başkası' WHERE ReopenedAtUtc IS NULL",
            "UPDATE MonthClosings SET [Month] = '2026-10-01'",
            "ALTER TABLE ClosedEmployees NOCHECK CONSTRAINT ALL; DELETE MonthClosings",
            "UPDATE MonthClosings SET ReopenedAtUtc = SYSUTCDATETIME() WHERE ReopenedAtUtc IS NULL",
        })
        {
            var yaz = () => TestSunucusu.CalistirAsync(ayse.Veritabani, sql);
            await yaz.Should().ThrowAsync<Exception>(sql);
        }

        (await ayse.AyAsync()).History.Should().HaveCount(2);
    }

    /// <summary>
    /// Kabul ölçütü: kapanan ay her yerde donmuş kayıttan okunur. Kartın tarihsiz alanları ve kanundaki sınır değişse de ekranlar aynı
    /// sayıyı gösterir; kapanış ekranı değişeni söyler.
    /// </summary>
    [Fact]
    public async Task KapananAy_HerYerdeDonmusKayittanOkunur()
    {
        var ayse = await HazirAsync(fikstur);
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 120));
        await ayse.Puantaj.YazAsync(Eksik("2026-11-12"));
        await ayse.Puantaj.RaporAsync("2026-11-16", "2026-11-18");
        var burak = await ayse.PersonelAsync("Burak");
        await burak.CikisYazAsync("2026-11-20");
        var once = await EkranlarAsync();
        await ayse.KapatAsync();

        (await EkranlarAsync()).Should().BeEquivalentTo(once, o => o.WithStrictOrdering().Excluding(e => e.Name == "Closing"));
        foreach (var kisi in new[] { ayse, burak })
        {
            var kart = await kisi.Izin.KartAsync();
            (await kisi.Izin.KartiDuzeltAsync(kart, kart.Employee with
            {
                FirstName = "Yeni" + kart.Employee.FirstName, WorkType = WorkType.PartTime,
                TerminationReason = kart.Employee.TerminationReason is null ? null : "04",
            })).EnsureSuccessStatusCode();
        }

        var sonra = await EkranlarAsync();
        sonra.Kisi.Totals.PremiumDays.Should().Be(once.Kisi.Totals.PremiumDays).And.NotBeNull("kısmi süreli hesap boş bırakırdı");
        sonra.Firma.People.Items.Select(p => p.Totals).Should().BeEquivalentTo(once.Firma.People.Items.Select(p => p.Totals));
        sonra.Firma.People.Items.Select(p => p.FirstName).Should().Equal("YeniAyşe", "YeniBurak");
        sonra.Hesap.Should().BeEquivalentTo(once.Hesap);
        sonra.Firma.Closing.Should().BeEquivalentTo(sonra.Kisi.Closing).And.NotBeNull();
        sonra.Kisi.Closing!.ClosedAtUtc.Kind.Should().Be(DateTimeKind.Utc, "işaretsiz saat ekranda üç saat kayar");
        (await ayse.Puantaj.FirmaAsync(2026, 11, "&onlyUnclear=true")).People.Total.Should().Be(0);
        (await ayse.Puantaj.FirmaAsync(2026, 11, "&page=2&pageSize=1")).People.Should().BeEquivalentTo(new { Total = 2 })
            .And.Subject.As<Application.Common.PagedResult<Application.Features.Timesheets.TimesheetRowDto>>().Items.Should().ContainSingle();
        (await ayse.AyAsync()).LaterChanges.Select(d => (d.Person.FirstName, d.Change)).Should().BeEquivalentTo(
        [
            ("YeniAyşe", LaterChange.WorkTypeChanged), ("YeniBurak", LaterChange.WorkTypeChanged),
            ("YeniBurak", LaterChange.TerminationReasonChanged),
        ]);

        async Task<(Application.Features.Timesheets.CompanyTimesheetDto Firma, Application.Features.Timesheets.EmployeeTimesheetDto Kisi, PeriodPayDto Hesap)>
            EkranlarAsync() =>
            (await ayse.Puantaj.FirmaAsync(2026, 11), await ayse.Puantaj.AyAsync(2026, 11), await ayse.Hesap.HesapAsync(2026, 11));
    }

    /// <summary>
    /// Kabul ölçütü: 23. ve 24. adımın okuduğu uç. Kapanıştan sonra değişebilen her şey kayıttadır, açık ayda ise hiçbir şey vermez.
    /// </summary>
    [Fact]
    public async Task OkumaUcu_YalnizKapaliAyiVerir_HerSeyKayittadir()
    {
        var ayse = await HazirAsync(fikstur);
        await TamamAsync(ayse.Hesap.KuralYazAsync(firma: true, "2026-01", null, (PayItem.DailyMeal, 200m)));
        await TamamAsync(ayse.Hesap.KuralYazAsync(firma: false, "2026-01", null, (PayItem.Overtime, 2m)));
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 120));
        await ayse.Puantaj.RaporAsync("2026-11-16", "2026-11-18");
        await ayse.CikisYazAsync("2026-11-20", "04");
        var aralikta = await ayse.PersonelAsync("Burak");
        await aralikta.CikisYazAsync("2026-12-10");
        (await OkuAsync()).Should().BeNull();
        var numara = await ayse.KapatAsync();

        var ay = (await OkuAsync())!;

        (ay.ClosingId, ay.Month, ay.ClosedAtUtc.Kind).Should().Be((numara, new TimesheetMonth(2026, 11), DateTimeKind.Utc));
        ay.Employments.Should().HaveCount(2);
        ay.Employments.Single(d => d.EmployeeId == aralikta.Izin.Personel).Should().BeEquivalentTo(
            new { LeftOn = (DateOnly?)null, TerminationReason = (string?)null }, "aralıkta ayrılan kasımda çalışıyordur");
        var ayin = ay.Employments.Single(d => d.EmployeeId == ayse.Izin.Personel);
        ayin.Should().BeEquivalentTo(new
        {
            EmployeeId = ayse.Izin.Personel, Month = Tarih("2026-11-01"), HiredOn = Tarih("2025-01-06"), LeftOn = Tarih("2026-11-20"),
            TerminationReason = "04", Wage = new WageTerms(45_000m, WageBasis.Gross), Insurance = InsuranceStatus.FullCoverage,
            Incentive = "05510", Disability = DisabilityDegree.None, AppliesMinimumWageExemption = true, ExtraPayTotal = 3_200m,
        });
        (ayin.Totals.PremiumDays, ayin.Totals.MissingDays, ayin.Totals.OvertimeMinutes, ayin.Totals.MealDays).Should().Be((17, 3, 120, 12));
        ayin.Totals.MissingByReason.Should().ContainSingle().Which.Reason!.Code.Should().Be("sick");
        ayin.Days.Should().HaveCount(30);
        (ayin.Days[15].Kind, ayin.Days[15].Leave!.Code, ayin.Days[20].Kind).Should().Be((TimesheetDayKind.Missing, "sick", TimesheetDayKind.OutsideEmployment));
        PayRates.Restore(ayin.Rates).Find(PayItem.Overtime).Should().Be(new AppliedRate(PayItem.Overtime, 2m, PayRateSource.Employee));

        await ayse.GeriAcAsync(numara);
        (await OkuAsync()).Should().BeNull("geri açılan ayın sayıları kesin değildir");

        async Task<ClosedMonth?> OkuAsync()
        {
            await using var kapsam = await fikstur.Kimlik.Uygulama.Services.GetRequiredService<TenantScopeFactory>()
                .OpenAsync(ayse.Izin.Firma.Id, CancellationToken.None);
            return await kapsam.ServiceProvider.GetRequiredService<IClosedMonthReader>().FindAsync(new(2026, 11), CancellationToken.None);
        }
    }

    /// <summary>
    /// Kabul ölçütü: ay içinde çıkıp yeniden giren kişinin iki dönemi ayrı donar; ücret, kişisel kural ve sigorta durumu dönem
    /// dönem yazılır, birininki ötekine geçmez.
    /// </summary>
    [Fact]
    public async Task AyniAydaCikipDonen_IkiDonemAyriDonar()
    {
        var ayse = await HazirAsync(fikstur);
        await TamamAsync(ayse.Hesap.KuralYazAsync(firma: false, "2026-01", null, (PayItem.Overtime, 3m)));
        await ayse.CikipDonsunAsync("2026-11-10", "2026-11-16");
        await ayse.Puantaj.YazAsync(Calisma("2026-11-09", 60));
        await ayse.Puantaj.YazAsync(Calisma("2026-11-17", 60));
        (await ayse.AyAsync()).Items.Where(s => s.Date is not null).Select(s => (s.Gap, s.Notice, s.Date)).Should().Equal(
            [(ClosingGap.WageMissing, null, Tarih("2026-11-16")), (ClosingGap.InsuranceMissing, null, Tarih("2026-11-16")),
                (null, PayNotice.EmployeeRuleLapsed, Tarih("2026-11-16"))], "eksik olan yalnız yeni dönemdedir");

        foreach (var ortasi in new[] { "2026-11-15", "2026-11-17" })
        {
            (await ayse.Hesap.UcretYazAsync(ortasi, 60_000m)).StatusCode.Should().Be(HttpStatusCode.BadRequest, "ne ay başı ne işe dönüş günü");
            (await ayse.Hesap.KuralYazAsync(firma: false, ortasi, null, (PayItem.Overtime, 2m))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        (await ayse.Hesap.KuralYazAsync(firma: true, "2026-11-16", null, (PayItem.Overtime, 2m))).StatusCode
            .Should().Be(HttpStatusCode.BadRequest, "firmanın kuralı ay ortasında değişmez");
        await TamamAsync(ayse.Hesap.UcretYazAsync("2026-11-16", 90_000m, WageBasis.Net));
        await TamamAsync(ayse.Hesap.KuralYazAsync(firma: false, "2026-11-16", null, (PayItem.Overtime, 2m)));
        await TamamAsync(ayse.DurumYazAsync("2026-11-16", Durum with { Insurance = InsuranceStatus.SupportPremium }));
        var acik = await ayse.Hesap.DonemlerAsync(2026, 11);
        await ayse.KapatAsync();

        (await ayse.Hesap.DonemlerAsync(2026, 11)).Should().BeEquivalentTo(acik, o => o.WithStrictOrdering());
        acik.Select(d => (d.HiredOn, d.LeftOn, d.Wage, d.Total)).Should().Equal(
            (Tarih("2025-01-06"), Tarih("2026-11-10"), new WageTerms(45_000m, WageBasis.Gross), 600m),
            (Tarih("2026-11-16"), null, new WageTerms(90_000m, WageBasis.Net), 800m));
        (await ayse.AyAsync()).Should().BeEquivalentTo(new { People = 1, Movements = new[] { new { LeftOn = (DateOnly?)Tarih("2026-11-10") }, new { LeftOn = (DateOnly?)null } } });
        await using var kapsam = await fikstur.Kimlik.Uygulama.Services.GetRequiredService<TenantScopeFactory>()
            .OpenAsync(ayse.Izin.Firma.Id, CancellationToken.None);
        var ay = await kapsam.ServiceProvider.GetRequiredService<IClosedMonthReader>().FindAsync(new(2026, 11), CancellationToken.None);
        ay!.Employments.Select(d => (d.HiredOn, d.LeftOn, d.TerminationReason, d.Insurance, d.Totals.PremiumDays, d.Totals.OvertimeMinutes))
            .Should().Equal(
                (Tarih("2025-01-06"), Tarih("2026-11-10"), "03", InsuranceStatus.FullCoverage, 10, 60),
                (Tarih("2026-11-16"), null, null, InsuranceStatus.SupportPremium, 15, 60));
    }

    /// <summary>Ayın tamamına yazılan yemek gününün hangi döneme ait olduğu bilinmez; ay o düzelmeden kapanmaz.</summary>
    [Fact]
    public async Task IkiDonemliAydaYemekGunuKaydi_Engeller()
    {
        var ayse = await HazirAsync(fikstur);
        var yemek = await ayse.Puantaj.YazAsync(Yemek("2026-11-01", "2026-11-30", 15));
        await ayse.CikipDonsunAsync("2026-11-10", "2026-11-16");

        (await ayse.AyAsync()).Items.Where(s => s.IsBlocker).Select(s => s.Issue).Should().Equal(TimesheetIssueKind.MealDaysInTwoPeriods);
        (await ayse.Puantaj.GeriAlAsync(yemek)).EnsureSuccessStatusCode();
        await ayse.KapatAsync();
    }

    /// <summary>
    /// Yeni personel kapalı aya bakılmadan eklenir: özlük kaydı kapanışı beklemez. Donmuş ay değişmez; eklenenin orada
    /// olmadığı kapanış ekranında ve kendi sayfasında söylenir.
    /// </summary>
    [Fact]
    public async Task KapanistanSonraEklenen_DonmusAyaGirmez_AmaSoylenir()
    {
        var ayse = await HazirAsync(fikstur);
        var kapanis = await ayse.KapatAsync();
        var burak = Yeni(ayse, await ayse.Izin.PersonelEkleAsync("2026-11-16", "Burak"));

        (await ayse.Puantaj.FirmaAsync(2026, 11)).People.Items.Select(p => p.FirstName).Should().Equal("Ayşe");
        var ayi = await burak.Puantaj.AyAsync(2026, 11);
        (ayi.IsLeftOut, ayi.Totals.PremiumDays, ayi.Days.All(g => g.Kind == TimesheetDayKind.OutsideEmployment)).Should().Be((true, 0, true));
        (await burak.Hesap.DonemlerAsync(2026, 11)).Should().BeEmpty();
        (await ayse.AyAsync()).LaterChanges.Should().ContainSingle().Which.Should().Be(
            new LaterChangeDto(new(burak.Izin.Personel, "Burak", "Yılmaz"), LaterChange.EmployeeAdded));
        (await burak.DisindaKaldigiAylarAsync()).Should().Equal(Tarih("2026-11-01"));
        (await ayse.DisindaKaldigiAylarAsync()).Should().BeEmpty();
        await TamamAsync(burak.Hesap.UcretYazAsync("2026-11", 40_000m));

        await ayse.GeriAcAsync(kapanis);
        (await burak.DisindaKaldigiAylarAsync()).Should().BeEmpty();
        await ayse.KapatAsync();
        (await ayse.AyAsync()).Should().BeEquivalentTo(new { People = 2, LaterChanges = Array.Empty<object>() });
        (await burak.Puantaj.AyAsync(2026, 11)).Should().BeEquivalentTo(new { IsLeftOut = false });
    }

    /// <summary>Onaylanan, ekranda görülen aydır: listeye bakılırken sayı değiştiyse kapanmaz, yeniden bakılması istenir.</summary>
    [Fact]
    public async Task ListedenSonraSayiDegisirse_Kapanmaz()
    {
        var ayse = await HazirAsync(fikstur);
        var gorulen = (await ayse.AyAsync()).Fingerprint;
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 60));

        await ReddedilirAsync(ayse.KapatDeneAsync(ozet: gorulen), HttpStatusCode.Conflict, "record_changed");
        (await ayse.KapatDeneAsync(ozet: null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var gonderim = Guid.NewGuid();
        var guncel = (await ayse.AyAsync()).Fingerprint;
        await TamamAsync(ayse.KapatDeneAsync(ozet: guncel, gonderim: gonderim));
        await TamamAsync(ayse.KapatDeneAsync(ozet: guncel, gonderim: gonderim));
        await ReddedilirAsync(ayse.KapatDeneAsync(ozet: guncel), HttpStatusCode.Conflict, "record_changed");
        var kapanis = (await ayse.AyAsync()).History.Should().ContainSingle("yinelenen gönderim ikinci kapanış açmaz").Which.Id;
        await ayse.GeriAcAsync(kapanis);
        await ReddedilirAsync(ayse.KapatDeneAsync(ozet: guncel, gonderim: gonderim), HttpStatusCode.Conflict, "record_changed");
        (await ayse.AyAsync()).State.Should().Be(MonthState.Reopened, "eski onay yeniden kullanılamaz");
    }

    /// <summary>Kabul ölçütü: öteki firma ve erişimi olmayan kişi ne görür, ne kapatır, ne açar.</summary>
    [Fact]
    public async Task OtekiFirmadan_GorunmezVeDegistirilemez()
    {
        var ayse = await HazirAsync(fikstur);
        var kapanis = await ayse.KapatAsync();
        var oteki = await HazirAsync(fikstur);
        (await oteki.AyAsync()).Should().BeEquivalentTo(new { State = MonthState.Open, History = Array.Empty<object>() });
        await ReddedilirAsync(oteki.GeriAcDeneAsync(kapanis), HttpStatusCode.NotFound);

        var yabanci = new Kapanislar(new(new(ayse.Izin with { Token = oteki.Izin.Token })));
        foreach (var istek in new[] { yabanci.AyDeneAsync(), yabanci.KapatDeneAsync(), yabanci.GeriAcDeneAsync(kapanis) })
        {
            (await istek).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        (await ayse.YilAsync())[10].State.Should().Be(MonthState.Closed);
    }

    /// <summary>
    /// Donmuş kayıttaki ücret, izin türü, engellilik, teşvik ve ayrılış nedeni şifrelidir; geri açma gerekçesi de. Bütün
    /// düzeyler açık günlüğe ve hata yanıtlarına düşmezler.
    /// </summary>
    [Fact]
    public async Task DonmusKayit_Sifrelidir_GunlugeVeHataYanitinaDusmez()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var ayse = await HazirAsync(fikstur);
        await TamamAsync(ayse.Hesap.UcretYazAsync("2026-11", 9_873_123.45m));
        await TamamAsync(ayse.DurumYazAsync("2026-11", Durum with { Incentive = "14857", Disability = DisabilityDegree.Second }));
        await ayse.Puantaj.RaporAsync("2026-11-16", "2026-11-18");
        await ayse.CikisYazAsync("2026-11-20", "25");
        var izlenen = ayse.Uygulamada(uygulama);
        const string Gerekce = "Ayşenin ameliyat raporu";
        var ozet = (await ayse.AyAsync()).Fingerprint!;

        var kapanis = await izlenen.KapatAsync();
        await TamamAsync(izlenen.GeriAcDeneAsync(kapanis, Gerekce));
        await izlenen.KapatAsync();
        await izlenen.Puantaj.AyAsync(2026, 11);
        await izlenen.Puantaj.FirmaAsync(2026, 11);
        await izlenen.Hesap.HesapAsync(2026, 11);
        await TestSunucusu.CalistirAsync(ayse.Veritabani, """
            DISABLE TRIGGER TR_ClosedEmployees_Immutable ON ClosedEmployees;
            UPDATE ClosedEmployees SET RecordProtected = N'bozuk' WHERE MonthClosingId = (SELECT MAX(Id) FROM MonthClosings);
            """);
        List<string> yanitlar = [];
        foreach (var istek in new[]
        {
            izlenen.KapatDeneAsync(), izlenen.GeriAcDeneAsync(kapanis, Gerekce + "!"), izlenen.AyDeneAsync(), izlenen.Puantaj.AyDeneAsync(2026, 11),
            izlenen.Hesap.HesapDeneAsync(2026, 11), izlenen.Puantaj.FirmaDeneAsync("year=2026&month=11"),
        })
        {
            var yanit = await istek;
            yanit.StatusCode.Should().Be(HttpStatusCode.Conflict);
            yanitlar.Add(await yanit.Content.ReadAsStringAsync());
        }

        yanitlar.Skip(2).Should().OnlyContain(y => y.Contains("closed_month_unreadable"), "yerine canlı hesap gösterilmez");
        string[] gizliler = ["9873123.", "9873123,", "14857", "Second", "sick", "PremiumDays", "ameliyat", ozet];
        yanitlar.AddRange(gunluk.Olaylar.Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception));
        yanitlar.Should().Contain(y => y.Contains("INSERT INTO [MonthClosings]") || y.Contains("INTO [MonthClosings]"), "günlük gerçekten en ayrıntılı düzeyde");
        yanitlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();
        (await TestSunucusu.OkuAsync<string>(ayse.Veritabani,
            "SELECT CONCAT((SELECT * FROM MonthClosings FOR JSON PATH), (SELECT * FROM ClosedEmployees FOR JSON PATH))"))
            .Should().Contain("RecordProtected").And.Contain("ReopenReasonProtected").And.NotContainAny(gizliler);
    }

    /// <summary>Satırlar arasında yer değiştirmiş donmuş kayıt başkasının ayı olarak gösterilmez.</summary>
    [Fact]
    public async Task BaskasininDonmusKaydi_Gosterilmez()
    {
        var ayse = await HazirAsync(fikstur);
        await ayse.PersonelAsync("Burak");
        await ayse.KapatAsync();
        await TestSunucusu.CalistirAsync(ayse.Veritabani, """
            DISABLE TRIGGER TR_ClosedEmployees_Immutable ON ClosedEmployees;
            UPDATE ClosedEmployees SET RecordProtected = (SELECT TOP 1 RecordProtected FROM ClosedEmployees ORDER BY Id DESC);
            """);

        await ReddedilirAsync(ayse.Puantaj.AyDeneAsync(2026, 11), HttpStatusCode.Conflict, "closed_month_unreadable");
    }

    private static Kapanislar Yeni(Kapanislar firma, Izin.Izinler personel) => new(new(new(personel)));

    private sealed class Saat(string an) : TimeProvider
    {
        private readonly DateTimeOffset _an = DateTimeOffset.Parse(an);

        public override DateTimeOffset GetUtcNow() => _an;
    }
}
