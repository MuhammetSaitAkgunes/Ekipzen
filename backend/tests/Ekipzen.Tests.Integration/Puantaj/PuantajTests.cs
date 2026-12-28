using System.Net;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Puantaj.Puantajlar;

namespace Ekipzen.Tests.Integration.Puantaj;

/// <summary>Puantaj uçları, gerçek SQL Server ve gerçek erişim kapısıyla. Kasım 2026'da hafta içi 21 gün, tatil yok.</summary>
public sealed class PuantajTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    /// <summary>Kabul ölçütü: ay, hiçbir şey yazılmadan herkes tam açılır.</summary>
    [Fact]
    public async Task AyAcilinca_HerkesTamdir()
    {
        var ayse = await HazirAsync();
        var cumartesili = await ayse.PersonelEkleAsync(ad: "Burak");
        (await cumartesili.Izin.KisiDuzeniYazAsync(DuzenGunu, CumartesiCalisan())).StatusCode.Should().Be(HttpStatusCode.OK);
        await ayse.PersonelEkleAsync("2026-11-16", "Can");
        await ayse.PersonelEkleAsync("2026-12-01", "Deniz");

        var ay = await ayse.FirmaAsync(2026, 11);

        ay.Unclear.Should().Be(0);
        ay.People.Items.Select(k => (k.FirstName, k.Totals.WorkedDays, k.Totals.WeeklyRestDays, k.Totals.PremiumDays)).Should().Equal(
            [("Ayşe", 21, 9, 30), ("Burak", 25, 5, 30), ("Can", 11, 4, 15)], "aralıkta giren kasımda görünmez");
        ay.People.Items.Should().OnlyContain(k => k.Issues.Count == 0 && k.Days.Count == 30);
    }

    /// <summary>Kabul ölçütü: onaylı izin ve resmî tatil kendiliğinden görünür, izin iptal edilince ay düzelir.</summary>
    [Fact]
    public async Task OnayliIzinVeTatil_KendiligindenGorunur_IptalAyiDuzeltir()
    {
        var ayse = await HazirAsync();
        await ayse.Izin.AcilisAsync("2025-12-31", 10);
        var once = await ayse.AyAsync(2026, 10);
        once.Days[28].Should().BeEquivalentTo(new { Kind = TimesheetDayKind.Holiday, Holiday = "Cumhuriyet Bayramı" });

        var talep = await ayse.Izin.GirAsync(IzinKarti("2026-10-26", "2026-11-01"));
        var beklerken = await ayse.AyAsync(2026, 10);
        beklerken.Totals.Should().BeEquivalentTo(once.Totals, "karar verilmeden gün değişmez");
        beklerken.Issues.Should().Equal(new TimesheetIssueDto(TimesheetIssueKind.LeavePending, true, Tarih("2026-10-26"), null));
        (await ayse.FirmaAsync(2026, 10)).Unclear.Should().Be(1);

        var onayli = await ayse.Izin.OnaylaAsync(talep);
        var izinli = await ayse.AyAsync(2026, 10);
        izinli.Totals.Should().BeEquivalentTo(new { AnnualLeaveDays = 4, HolidayDays = 1, WorkedDays = 17, PremiumDays = 30 });
        izinli.Leaves.Should().ContainSingle().Which.Should().BeEquivalentTo(onayli);
        izinli.Issues.Should().BeEmpty();

        await ayse.Izin.IptalAsync(onayli);
        (await ayse.AyAsync(2026, 10)).Should().BeEquivalentTo(once);
    }

    /// <summary>
    /// Kabul ölçütü: nedeniyle eksik gün, rapor ve mesai doğru toplamı değiştirir. Aynısını firma yetkilisi de müşavir de
    /// yapar, öteki rol aynı ayı görür.
    /// </summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task EksikGunRaporVeMesai_DogruToplamiDegistirir(AccessRole rol)
    {
        var (yetkili, musavir) = await IkiRolAsync();
        var (yapan, bakan) = rol == AccessRole.CompanyAdmin ? (yetkili, musavir) : (musavir, yetkili);

        await yapan.YazAsync(Eksik("2026-11-03") with { Note = "Haber vermedi" });
        await yapan.RaporAsync("2026-11-05", "2026-11-09");
        await yapan.YazAsync(Calisma("2026-11-10", 120));
        await yapan.YazAsync(Calisma("2026-11-15", 300, TimesheetEntryKind.RestDayWork));

        var ay = await bakan.AyAsync(2026, 11);
        ay.Totals.Should().BeEquivalentTo(new
        {
            PremiumDays = 24, MissingDays = 6, WorkedDays = 18, MealDays = 18, OvertimeMinutes = 120, RestDayWorkDays = 1,
            RestDayWorkMinutes = 300,
        });
        ay.Totals.MissingByReason.Select(n => (n.Reason!.Name, n.Days)).Should().Equal(("Devamsızlık", 1), ("İstirahat", 5));
        ay.Entries[0].Entry.Note.Should().Be("Haber vermedi");
        ay.Issues.Should().BeEmpty();
        (await bakan.FirmaAsync(2026, 11)).People.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { ay.EmployeeId, ay.FirstName, ay.LastName, ay.Days, ay.Totals, ay.Issues });
        (await bakan.NedenlerAsync()).Select(n => n.Name).Should().Contain("Devamsızlık").And.NotContain("İstirahat");
    }

    /// <summary>Kabul ölçütü: öteki firma hiçbir şey görmez ve değiştiremez. İki firmada da aynı numaralı personel vardır.</summary>
    [Fact]
    public async Task OtekiFirmadanVeBaskaPersonelden_GorunmezDegistirilemez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await MusavirinFirmasiAsync("A Ltd.", eposta, token);
        var b = await MusavirinFirmasiAsync("B Ltd.", eposta, token);
        a.Izin.Personel.Should().Be(b.Izin.Personel, "denemenin anlamı numaraların aynı olmasına bağlı");
        var kayit = await a.YazAsync(Eksik("2026-11-03"));
        var komsu = await a.PersonelEkleAsync(ad: "Burak");

        foreach (var baska in new[] { b, komsu })
        {
            (await baska.AyAsync(2026, 11)).Should().BeEquivalentTo(new { Totals = new { PremiumDays = 30, MissingDays = 0 } });
            (await baska.AyAsync(2026, 11)).Entries.Should().BeEmpty();
            (await baska.GeriAlAsync(kayit)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await baska.YazDeneAsync(Eksik("2026-11-04"), yerine: kayit)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        (await b.FirmaAsync(2026, 11)).People.Items.Should().ContainSingle().Which.Totals.MissingDays.Should().Be(0);
        var olmayan = new Puantajlar(b.Izin with { Personel = komsu.Izin.Personel });
        (await olmayan.AyDeneAsync(2026, 11)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await olmayan.YazDeneAsync(Eksik("2026-11-04"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await olmayan.RaporDeneAsync("2026-11-04", "2026-11-04")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await a.AyAsync(2026, 11)).Entries.Should().ContainSingle().Which.Should().BeEquivalentTo(kayit);
    }

    /// <summary>Düzeltme eskisini geri alıp yenisini yazar; geri alınan kayıt silinmez ama sayılmaz.</summary>
    [Fact]
    public async Task DuzeltmeVeGeriAlma_TekIslemdir_EskisiVeritabanindaKalir()
    {
        var ayse = await HazirAsync();
        var ilk = await ayse.YazAsync(Eksik("2026-11-03", "2026-11-05"));

        var gonderim = Guid.NewGuid();
        var duzeltilen = await ayse.YazAsync(Eksik("2026-11-04", "2026-11-04", "strike"), gonderim, ilk);
        (await ayse.YazAsync(Eksik("2026-11-04", "2026-11-04", "strike"), gonderim, ilk))
            .Should().BeEquivalentTo(duzeltilen, "yanıtı ulaşmayan düzeltme yinelenir");
        (await ayse.AyAsync(2026, 11)).Should().BeEquivalentTo(new { Totals = new { MissingDays = 1 } });

        await SorunBekleAsync(await ayse.YazDeneAsync(Eksik("2026-11-06"), yerine: ilk), "record_changed");
        await SorunBekleAsync(await ayse.GeriAlAsync(duzeltilen with { Version = [1] }), "record_changed");
        await SorunBekleAsync(
            await ayse.YazDeneAsync(Eksik("2027-11-06") with { StartDate = Tarih("2020-01-01") }, yerine: duzeltilen), null, HttpStatusCode.BadRequest);
        await SorunBekleAsync(
            await ayse.YazDeneAsync(Calisma("2026-11-14", 60, TimesheetEntryKind.HolidayWork), yerine: duzeltilen), null, HttpStatusCode.BadRequest);
        (await ayse.AyAsync(2026, 11)).Entries.Should().ContainSingle("reddedilen düzeltme eskisini geri almaz")
            .Which.Should().BeEquivalentTo(duzeltilen);

        (await ayse.GeriAlAsync(duzeltilen)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ayse.GeriAlAsync(duzeltilen)).StatusCode.Should().Be(HttpStatusCode.NoContent, "yinelenen istek hata değildir");
        (await ayse.AyAsync(2026, 11)).Totals.PremiumDays.Should().Be(30);
        (await TestSunucusu.OkuAsync<int>(ayse.Izin.Firma.DatabaseName,
            "SELECT COUNT(*) FROM TimesheetEntries WHERE WithdrawnAtUtc IS NOT NULL AND WithdrawnByUserId IS NOT NULL")).Should().Be(2);
    }

    [Fact]
    public async Task AyniGonderim_IkinciKayitAcmaz_BaskaIcerikleReddedilir()
    {
        var ayse = await HazirAsync();
        var gonderim = Guid.NewGuid();
        var kayit = await ayse.YazAsync(Calisma("2026-11-10", 60), gonderim);

        (await ayse.YazAsync(Calisma("2026-11-10", 60), gonderim)).Should().BeEquivalentTo(kayit);
        await SorunBekleAsync(await ayse.YazDeneAsync(Calisma("2026-11-10", 90), gonderim), "already_submitted");

        var rapor = Guid.NewGuid();
        var ilk = await ayse.RaporAsync("2026-11-12", "2026-11-13", rapor);
        ilk.Status.Should().Be(LeaveRequestStatus.Approved);
        (await ayse.RaporAsync("2026-11-12", "2026-11-13", rapor)).Should().BeEquivalentTo(ilk);
        (await ayse.AyAsync(2026, 11)).Totals.Should().BeEquivalentTo(new { OvertimeMinutes = 60, MissingDays = 2 });
    }

    /// <summary>Aynı anda gelen iki kayıt da birbirini görür: personelin satırı kilitlenir.</summary>
    [Fact]
    public async Task AyniAndaIkiKayit_YalnizBiriYazilir()
    {
        var ayse = await HazirAsync();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ayse.YazDeneAsync(Eksik("2026-11-10"))));

        yanitlar.Count(y => y.StatusCode == HttpStatusCode.OK).Should().Be(1);
        yanitlar.Count(y => y.StatusCode == HttpStatusCode.Conflict).Should().Be(5);
        (await ayse.AyAsync(2026, 11)).Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task BagdasmayanKayit_NedeniyleReddedilir()
    {
        var ayse = await HazirAsync();
        await ayse.YazAsync(Eksik("2026-11-03"));
        await ayse.YazAsync(Calisma("2026-11-10", 60));
        await ayse.YazAsync(Yemek("2026-11-01", "2026-11-30", 24));
        await ayse.Izin.GirAsync(IzinKarti("2026-11-17", "2026-11-18", "unpaid"));

        await SorunBekleAsync(await ayse.YazDeneAsync(Eksik("2026-11-02", "2026-11-04")), "timesheet_entry_overlaps");
        await SorunBekleAsync(await ayse.YazDeneAsync(Calisma("2026-11-03", 60)), "timesheet_entry_overlaps");
        await SorunBekleAsync(await ayse.YazDeneAsync(Eksik("2026-11-10")), "timesheet_entry_overlaps");
        await SorunBekleAsync(await ayse.YazDeneAsync(Calisma("2026-11-10", 90)), "timesheet_entry_overlaps");
        await SorunBekleAsync(await ayse.YazDeneAsync(Yemek("2026-11-01", "2026-11-30", 20)), "timesheet_entry_overlaps");
        await SorunBekleAsync(await ayse.YazDeneAsync(Eksik("2026-11-18")), "leave_overlaps");
        await SorunBekleAsync(await ayse.YazDeneAsync(Calisma("2026-11-17", 60)), "leave_overlaps");
        (await TarihHatasiAsync(ayse, Calisma("2026-11-11", 60, TimesheetEntryKind.HolidayWork))).Should().Be("Bu gün resmî tatil değil.");
        (await TarihHatasiAsync(ayse, Calisma("2026-11-11", 60, TimesheetEntryKind.RestDayWork)))
            .Should().Be("Bu gün, personelin çalışma düzeninde hafta tatili değil.");
        (await TarihHatasiAsync(ayse, Eksik("2025-01-05", "2025-01-07"))).Should().StartWith("Tarih, personelin çalıştığı");
        (await TarihHatasiAsync(ayse, Yemek("2025-02-01", "2025-02-28", 5) with { StartDate = Tarih("2024-02-01"), EndDate = Tarih("2024-02-29") }))
            .Should().StartWith("Puantaj yalnız");
        (await ayse.YazDeneAsync(Calisma("2026-11-10", 60, TimesheetEntryKind.ExtraHours))).StatusCode
            .Should().Be(HttpStatusCode.OK, "aynı günde iki ayrı tür olabilir");

        var ay = await ayse.AyAsync(2026, 11);
        (ay.Totals.MealDays, ay.Totals.WorkedDays).Should().Be((24, 20));
        ay.Issues.Select(i => i.Kind).Should().Contain(TimesheetIssueKind.MealDaysExceedWorkedDays);
    }

    /// <summary>30 Ağustos 2026 pazar: aynı saat hem hafta tatili hem resmî tatil çalışması olarak yazılamaz.</summary>
    [Fact]
    public async Task PazaraDusenBayramdaCalisma_TekKezYazilir()
    {
        var ayse = await HazirAsync();

        (await TarihHatasiAsync(ayse, Calisma("2026-08-30", 300, TimesheetEntryKind.HolidayWork)))
            .Should().Be("Bu gün hafta tatili. Çalışmayı hafta tatilinde çalışma olarak yazın.");
        await ayse.YazAsync(Calisma("2026-08-30", 300, TimesheetEntryKind.RestDayWork));
        await ayse.YazAsync(Calisma("2026-10-29", 300, TimesheetEntryKind.HolidayWork));

        (await ayse.AyAsync(2026, 8)).Totals.Should().BeEquivalentTo(new { RestDayWorkDays = 1, HolidayWorkDays = 0 });
        (await ayse.AyAsync(2026, 10)).Totals.HolidayWorkDays.Should().Be(1);
    }

    /// <summary>Firma ayı yalnız ekranın gösterdiğini taşır; notlar ve gerekçeler kişinin kendi ayında kalır.</summary>
    [Fact]
    public async Task FirmaninAyi_NotVeGerekceTasimaz()
    {
        var ayse = await HazirAsync();
        await ayse.YazAsync(Eksik("2026-11-03") with { Note = "Haber vermedi" });
        await ayse.Izin.GirAsync(IzinKarti("2026-11-10", "2026-11-11", "unpaid") with { Note = "Annesi hasta" });

        var firma = await (await ayse.FirmaDeneAsync("year=2026&month=11")).Content.ReadAsStringAsync();
        var kisi = await (await ayse.AyDeneAsync(2026, 11)).Content.ReadAsStringAsync();

        firma.Should().Contain("LeavePending").And.NotContainAny("Haber vermedi", "Annesi hasta");
        kisi.Should().ContainAll("Haber vermedi", "Annesi hasta");
    }

    /// <summary>Sonradan gelen rapor, devamsızlık yazılan günün önüne geçer; kayıt geri alınana kadar ay belirsizdir.</summary>
    [Fact]
    public async Task DevamsizligaSonradanRaporGelirse_RaporSayilir_KayitBildirilir()
    {
        var ayse = await HazirAsync();
        var kayit = await ayse.YazAsync(Eksik("2026-11-03"));
        await ayse.RaporAsync("2026-11-03", "2026-11-04");

        var ay = await ayse.AyAsync(2026, 11);
        ay.Totals.MissingByReason.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Reason = new { Code = "sick" }, Days = 2 });
        ay.Issues.Should().Equal(new TimesheetIssueDto(TimesheetIssueKind.EntryOverlapsLeave, true, Tarih("2026-11-03"), kayit.Id));

        await ayse.GeriAlAsync(kayit);
        (await ayse.AyAsync(2026, 11)).Issues.Should().BeEmpty();
    }

    /// <summary>Kabul ölçütü: ay içinde ayrılıp aynı ay dönen kişi iki döneminin günleriyle sayılır.</summary>
    [Fact]
    public async Task AyniAyAyrilipDonen_IkiDonemiyleSayilir_AyrilistanSonrakiKayitBildirilir()
    {
        var ayse = await HazirAsync();
        var mesai = await ayse.YazAsync(Calisma("2026-11-11", 60));
        var kart = await ayse.Izin.KartAsync();
        (await ayse.Izin.KartiDuzeltAsync(kart, kart.Employee with { TerminationDate = Tarih("2026-11-06") })).EnsureSuccessStatusCode();
        var ayrilan = await ayse.Izin.KartAsync();
        (await ayse.Izin.YenidenIseAlAsync(ayrilan, ayrilan.Employee with { HireDate = Tarih("2026-11-23"), TerminationDate = null }))
            .EnsureSuccessStatusCode();

        var ay = (await ayse.FirmaAsync(2026, 11)).People.Items.Should().ContainSingle().Subject;

        ay.Totals.Should().BeEquivalentTo(new { PremiumDays = 14, WorkedDays = 11, OvertimeMinutes = 0 });
        ay.Issues.Should().Equal(new TimesheetIssueDto(TimesheetIssueKind.EntryOutsideEmployment, true, Tarih("2026-11-11"), mesai.Id));
        (await ayse.FirmaAsync(2027, 1)).People.Items.Should().ContainSingle();
    }

    /// <summary>Yıllık sınır, yılın önceki aylarını da sayar; geri alınan ve önceki yıla düşen sayılmaz.</summary>
    [Fact]
    public async Task YillikFazlaCalisma_OncekiAylariSayar()
    {
        var ayse = await HazirAsync();
        await TestSunucusu.CalistirAsync(ayse.Izin.Firma.DatabaseName, $"""
            INSERT INTO TimesheetEntries (TenantId, EmployeeId, CreationRequestId, Kind, StartDate, EndDate, Minutes, CreatedAtUtc, CreatedByUserId, WithdrawnAtUtc)
            SELECT {ayse.Izin.Firma.Id}, {ayse.Izin.Personel}, NEWID(), N'Overtime', Gun, Gun, Dakika, SYSUTCDATETIME(), N'deneme', GeriAlma
            FROM (VALUES ('2026-01-05', 16140, NULL), ('2025-12-31', 600, NULL), ('2026-02-02', 600, SYSUTCDATETIME())) AS t(Gun, Dakika, GeriAlma)
            """);
        var mesai = await ayse.YazAsync(Calisma("2026-11-10", 60));
        (await ayse.AyAsync(2026, 11)).Issues.Should().BeEmpty("tam 270 saat");

        await ayse.YazAsync(Calisma("2026-11-10", 90), yerine: mesai);

        (await ayse.AyAsync(2026, 11)).Issues.Should().Equal(
            new TimesheetIssueDto(TimesheetIssueKind.YearlyOvertimeExceeded, false, null, null));
    }

    [Fact]
    public async Task FirmaninAyi_SayfalanirVeBelirsizlerSuzulur_TakvimdeOlmayanYilReddedilir()
    {
        var ayse = await HazirAsync();
        var burak = await ayse.PersonelEkleAsync(ad: "Burak");
        await ayse.PersonelEkleAsync(ad: "Can");
        await burak.Izin.GirAsync(IzinKarti("2026-11-17", "2026-11-18", "unpaid"));

        var belirsiz = await ayse.FirmaAsync(2026, 11, "&onlyUnclear=true");
        (belirsiz.Unclear, belirsiz.People.Total).Should().Be((1, 1));
        belirsiz.People.Items.Single().FirstName.Should().Be("Burak");
        var sayfa = await ayse.FirmaAsync(2026, 11, "&page=2&pageSize=2");
        (sayfa.Unclear, sayfa.People.Total, sayfa.People.Items.Single().FirstName).Should().Be((1, 3, "Can"));

        foreach (var sorgu in new[] { "year=2024&month=12", "year=2032&month=1", "year=2026&month=13", "" })
        {
            (await ayse.FirmaDeneAsync(sorgu)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        (await ayse.AyDeneAsync(2032, 1)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Düzen girilmemiş firmada ay tam gösterilmez.</summary>
    [Fact]
    public async Task CalismaDuzeniYoksa_AyBelirsizdir()
    {
        var ayse = await PuantajlarAsync();

        var ay = (await ayse.FirmaAsync(2026, 11));

        ay.Unclear.Should().Be(1);
        ay.People.Items.Single().Totals.WorkedDays.Should().BeNull();
        ay.People.Items.Single().Issues.Should().Equal(
            new TimesheetIssueDto(TimesheetIssueKind.WorkPatternMissing, true, Tarih("2026-11-01"), null));
    }

    /// <summary>
    /// Eksik gün nedeni ve not sağlık ya da ceza bilgisi taşıyabilir. Veritabanında şifrelidir; bütün düzeyler açık
    /// günlükte ve hata yanıtlarında görünmez.
    /// </summary>
    [Fact]
    public async Task NedenVeNot_VeritabanindaSifreli_GunlugeVeHataYanitinaDusmez()
    {
        var gunluk = new Gunluk();
        var ayse = await HazirAsync();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var izlenen = new Puantajlar(ayse.Izin with { Uygulama = uygulama });
        var kart = Eksik("2026-11-03", neden: "detention") with { Note = "Cezaevinde" };

        var kayit = await izlenen.YazAsync(kart);
        await izlenen.FirmaAsync(2026, 11);
        await izlenen.RaporAsync("2026-11-10", "2026-11-11");
        HttpResponseMessage[] hatalar =
        [
            await izlenen.YazDeneAsync(kart), await izlenen.YazDeneAsync(kart with { EndDate = null }),
            await izlenen.GeriAlAsync(kayit with { Version = [1] }),
        ];
        hatalar.Select(h => (int)h.StatusCode).Should().Equal(409, 400, 409);

        string[] gizliler = ["detention", "Tutukluluk", "Cezaevinde", "\"sick\"", "=sick", "'sick'", "= sick"];
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [TimesheetEntries]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();

        (await TestSunucusu.OkuAsync<string>(ayse.Izin.Firma.DatabaseName, "SELECT (SELECT * FROM TimesheetEntries FOR JSON PATH)"))
            .Should().Contain("ReasonProtected").And.NotContainAny("detention", "Cezaevinde");
        (await ayse.AyAsync(2026, 11)).Entries.Should().ContainSingle().Which.Entry.Should().Be(kart);
    }

    /// <summary>Anahtarı kaybolan kayıt ayı düşürmez, gün çalışılmış da sanılmaz.</summary>
    [Fact]
    public async Task SifresiAcilamayanKayit_BelirsizGelir()
    {
        var ayse = await HazirAsync();
        await ayse.YazAsync(Eksik("2026-11-03"));
        await ayse.RaporAsync("2026-11-10", "2026-11-11");
        await TestSunucusu.CalistirAsync(ayse.Izin.Firma.DatabaseName,
            "UPDATE TimesheetEntries SET ReasonProtected = N'bozuk'; UPDATE LeaveRequests SET TypeProtected = N'bozuk'");

        var ay = await ayse.AyAsync(2026, 11);

        ay.Entries.Single().Should().BeEquivalentTo(new { Unreadable = true, Entry = new { Reason = (string?)null } });
        ay.Issues.Select(i => i.Kind).Should().Equal(TimesheetIssueKind.EntryUnreadable, TimesheetIssueKind.LeaveUnreadable);
        (ay.Totals.MissingDays, ay.Totals.PremiumDays, ay.Totals.WorkedDays).Should().Be((1, null, null));
    }

    /// <summary>Uygulamayı atlayan bir yazma da türüne uymayan satır bırakamaz.</summary>
    [Theory]
    [InlineData("N'Absence', '2026-11-03', '2026-11-03', NULL, NULL, NULL")]
    [InlineData("N'Overtime', '2026-11-03', '2026-11-04', 60, NULL, NULL")]
    [InlineData("N'Overtime', '2026-11-03', '2026-11-03', NULL, NULL, NULL")]
    [InlineData("N'MealDays', '2026-11-01', '2026-11-30', NULL, NULL, NULL")]
    [InlineData("N'Absence', '2026-11-04', '2026-11-03', NULL, NULL, N'x'")]
    public async Task Veritabani_TuruneUymayanSatiriAlmaz(string degerler)
    {
        var ayse = await PuantajlarAsync();

        var yaz = () => TestSunucusu.CalistirAsync(ayse.Izin.Firma.DatabaseName, $"""
            INSERT INTO TimesheetEntries (TenantId, EmployeeId, CreationRequestId, CreatedAtUtc, CreatedByUserId, Kind, StartDate, EndDate, Minutes, MealDays, ReasonProtected)
            VALUES ({ayse.Izin.Firma.Id}, {ayse.Izin.Personel}, NEWID(), SYSUTCDATETIME(), N'deneme', {degerler})
            """);

        (await yaz.Should().ThrowAsync<Exception>()).WithMessage("*CK_TimesheetEntries*");
    }

    private static WorkDay[] CumartesiCalisan() =>
        [.. Hafta().Select(g => g.Day == DayOfWeek.Saturday ? g with { Kind = DayKind.Work, Minutes = 300 } : g with { Minutes = g.Minutes * 8 / 9 })];

    private static async Task SorunBekleAsync(HttpResponseMessage yanit, string? kod, HttpStatusCode durum = HttpStatusCode.Conflict)
    {
        yanit.StatusCode.Should().Be(durum, await yanit.Content.ReadAsStringAsync());
        (await SorunAsync(yanit)).Code.Should().Be(kod);
    }

    private static async Task<string> TarihHatasiAsync(Puantajlar puantaj, TimesheetEntryDetails kayit)
    {
        var yanit = await puantaj.YazDeneAsync(kayit);
        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        return (await SorunAsync(yanit)).Errors!["Entry.StartDate"][0];
    }

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<Puantajlar> PuantajlarAsync()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        return await new Puantajlar(new Izinler(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token, 0)).PersonelEkleAsync();
    }

    private async Task<Puantajlar> HazirAsync()
    {
        var puantaj = await PuantajlarAsync();
        (await puantaj.Izin.DuzenYazAsync(DuzenGunu, Hafta())).StatusCode.Should().Be(HttpStatusCode.OK);
        return puantaj;
    }

    private async Task<(Puantajlar Yetkili, Puantajlar Musavir)> IkiRolAsync()
    {
        var yetkili = await HazirAsync();
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, eposta);
        return (yetkili, new Puantajlar(yetkili.Izin with { Token = token }));
    }

    private async Task<Puantajlar> MusavirinFirmasiAsync(string ad, string eposta, string token)
    {
        var firma = await fikstur.KuruluFirmaAsync(ad);
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        return await new Puantajlar(new Izinler(fikstur, firma, token, 0)).PersonelEkleAsync();
    }
}
