using System.Net;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.Izin;

/// <summary>İzin uçları, gerçek SQL Server ve gerçek erişim kapısıyla.</summary>
public sealed class IzinTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    /// <summary>Pazartesiden pazara: 28 Ekim yarım, 29 Ekim tam tatil, sonu hafta sonu. Üç buçuk gün sayılır.</summary>
    private static readonly LeaveDetails BayramHaftasi = IzinKarti("2026-10-26", "2026-11-01");

    /// <summary>
    /// Kabul ölçütü: düzen ve açılış girilir; hafta sonuna ve resmî tatile yayılan izin onaylanınca doğru gün düşer,
    /// iptal edilince döner. Aynısını firma yetkilisi de müşavir de yapar, öteki rol aynı kaydı görür.
    /// </summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task HaftaSonuVeTatileYayilanIzin_OnaylanincaDuser_IptalEdilinceDoner(AccessRole rol)
    {
        var (yetkili, musavir) = await IkiRolAsync();
        var (yapan, bakan) = rol == AccessRole.CompanyAdmin ? (yetkili, musavir) : (musavir, yetkili);
        (await yapan.DuzenYazAsync(DuzenGunu, Hafta())).StatusCode.Should().Be(HttpStatusCode.OK);
        await yapan.AcilisAsync("2025-12-31", 10);
        var once = (await yapan.HesapAsync()).Available;

        var talep = await yapan.GirAsync(BayramHaftasi with { Note = "Memlekete gidiyor" });
        (talep.Status, talep.Days).Should().Be((LeaveRequestStatus.Pending, 3.5m));
        (await yapan.HesapAsync()).Available.Should().Be(once, "bekleyen talep bakiyeyi değiştirmez");
        (await bakan.BakiyelerAsync()).Items.Should().ContainSingle().Which.PendingDays.Should().Be(3.5m);

        var onayli = await yapan.OnaylaAsync(talep);
        (onayli.Status, onayli.Days).Should().Be((LeaveRequestStatus.Approved, 3.5m));
        var gorulen = await bakan.OkuAsync();
        gorulen.Requests.Should().ContainSingle().Which.Should().BeEquivalentTo(onayli);
        gorulen.Accounts.Should().ContainSingle().Which.Available.Should().Be(once - 3.5m);
        gorulen.Accounts[0].Entries.Should().ContainSingle(e => e.Kind == LeaveMovementKind.Usage)
            .Which.Should().BeEquivalentTo(new { Date = Tarih("2026-10-26"), Days = -3.5m, LeaveRequestId = talep.Id });
        (await bakan.BakiyelerAsync()).Items.Single().Should().BeEquivalentTo(
            new { Available = once - 3.5m, PendingDays = 0m, LacksOpening = false });

        (await yapan.IptalAsync(onayli)).Should().BeEquivalentTo(new { Status = LeaveRequestStatus.Cancelled, Days = 3.5m });
        var sonra = await bakan.HesapAsync();
        sonra.Available.Should().Be(once);
        sonra.Entries.Where(e => e.LeaveRequestId == talep.Id).Select(e => (e.Kind, e.Days)).Should().BeEquivalentTo(
            [(LeaveMovementKind.Usage, -3.5m), (LeaveMovementKind.UsageReversal, 3.5m)], "defterden satır silinmez");
    }

    /// <summary>Kabul ölçütü: öteki firma hiçbir şey görmez ve değiştiremez. İki firmada da aynı numaralı personel vardır.</summary>
    [Fact]
    public async Task OtekiFirmadanVeBaskaPersonelden_GorunmezDegistirilemez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await MusavirinFirmasiAsync("A Ltd.", eposta, token);
        var b = await MusavirinFirmasiAsync("B Ltd.", eposta, token);
        a.Personel.Should().Be(b.Personel, "denemenin anlamı numaraların aynı olmasına bağlı");
        await a.DuzenYazAsync(DuzenGunu, Hafta());
        await a.AcilisAsync("2025-12-31", 10);
        var talep = await a.GirAsync(BayramHaftasi);
        var komsu = await a.PersonelEkleAsync();

        (await b.DuzenlerAsync()).Should().BeEmpty();
        (await b.FirmaninIzinleriAsync()).Total.Should().Be(0);
        (await b.BakiyelerAsync()).Items.Should().ContainSingle().Which.PendingDays.Should().Be(0);
        foreach (var baska in new[] { b, komsu })
        {
            var gorulen = await baska.OkuAsync();
            gorulen.Requests.Should().BeEmpty();
            gorulen.Accounts.Single().Entries.Should().OnlyContain(e => e.Kind == null, "açılış öteki kaydındır");
            (await baska.OnaylaDeneAsync(talep)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await baska.KapatDeneAsync(talep, "ret")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await baska.KapatDeneAsync(talep, "iptal")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var olmayan = b with { Personel = komsu.Personel };
        (await olmayan.GetirAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await olmayan.GirDeneAsync(BayramHaftasi)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await olmayan.HareketDeneAsync(Duzeltme("2026-01-05", 1))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await a.OkuAsync()).Requests.Should().ContainSingle().Which.Status.Should().Be(LeaveRequestStatus.Pending);
    }

    [Fact]
    public async Task BakiyeYetmezse_OnayDurur_AvansAyricaKabulEdilirseGecer()
    {
        var izinler = await HazirAsync(acilis: 2);
        var talep = await izinler.GirAsync(IzinKarti("2026-01-02", "2026-01-06"));
        talep.Days.Should().Be(3, "cuma, pazartesi, salı");

        var sorun = await SorunAsync(await izinler.OnaylaDeneAsync(talep));
        (sorun.Status, sorun.Code, sorun.RecordId).Should().Be((409, "leave_balance_short", talep.Id));
        sorun.Title.Should().Be("İzin 3 gün, bu tarihte kullanılabilecek bakiye 2 gün.");
        (await izinler.HesapAsync()).Entries.Should().NotContain(e => e.Kind == LeaveMovementKind.Usage);

        (await izinler.OnaylaAsync(talep, avans: true)).Status.Should().Be(LeaveRequestStatus.Approved);
        (await izinler.HesapAsync()).Entries.Single(e => e.Kind == LeaveMovementKind.Usage).Balance.Should().Be(-1);
    }

    /// <summary>Yıllık izin olmayan izin bakiyeye dokunmaz, takvim günüyle sayılır; kanundaki süre yalnız bildirilir.</summary>
    [Fact]
    public async Task OtekiIzinler_BakiyedenDusmez_CalismaDuzeniGerektirmez()
    {
        var izinler = await IzinlerAsync();
        var once = await izinler.HesapAsync();

        var talep = await izinler.GirAsync(IzinKarti("2026-06-05", "2026-06-16", "paternity"));

        (talep.Days, talep.LegalLimit).Should().Be((12m, 10));
        (await izinler.OnaylaAsync(talep)).Days.Should().Be(12);
        (await izinler.HesapAsync()).Should().BeEquivalentTo(once);
    }

    [Fact]
    public async Task RetVeVazgecme_BakiyeyiDegistirmez_KapananTalepYenidenKararaAcilmaz()
    {
        var izinler = await HazirAsync(acilis: 10);
        var once = await izinler.HesapAsync();
        var reddedilen = await OkuAsync<LeaveRequestDto>(
            await izinler.KapatDeneAsync(await izinler.GirAsync(BayramHaftasi), "ret", "Yoğun hafta"));
        var vazgecilen = await izinler.IptalAsync(await izinler.GirAsync(BayramHaftasi));

        (reddedilen.Status, reddedilen.Reason, reddedilen.Days).Should().Be((LeaveRequestStatus.Rejected, "Yoğun hafta", null));
        vazgecilen.Status.Should().Be(LeaveRequestStatus.Cancelled);
        (await izinler.HesapAsync()).Should().BeEquivalentTo(once);
        foreach (var yanit in new[]
        {
            await izinler.OnaylaDeneAsync(reddedilen), await izinler.OnaylaDeneAsync(vazgecilen),
            await izinler.KapatDeneAsync(reddedilen, "iptal"), await izinler.KapatDeneAsync(vazgecilen, "ret"),
        })
        {
            (await SorunAsync(yanit)).Code.Should().Be("record_changed");
        }

        await izinler.GirAsync(BayramHaftasi);
    }

    [Fact]
    public async Task AyniGunlereIkinciIzin_Reddedilir_AyniAndaGelseDe()
    {
        var izinler = await HazirAsync(acilis: 10);

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 8).Select(no => izinler.GirDeneAsync(
            IzinKarti("2026-06-01", "2026-06-05", no % 2 == 0 ? "annual" : "unpaid"))));

        var ilk = await OkuAsync<LeaveRequestDto>(yanitlar.Should().ContainSingle(y => y.StatusCode == HttpStatusCode.OK).Which);
        var sorun = await SorunAsync(await izinler.GirDeneAsync(IzinKarti("2026-06-05", "2026-06-10", "sick")));
        (sorun.Status, sorun.Code, sorun.RecordId).Should().Be((409, "leave_overlaps", ilk.Id));
        await izinler.GirAsync(IzinKarti("2026-06-06", "2026-06-10", "sick"));
        await (await izinler.PersonelEkleAsync()).GirAsync(IzinKarti("2026-06-01", "2026-06-05"));
    }

    /// <summary>Yanıtı ulaşmayan istek yinelenir ya da iki sekmeden aynı anda gelir; bakiye bir kez değişir.</summary>
    [Fact]
    public async Task YinelenenVeEszamanliIstekler_BirKezYazar()
    {
        var izinler = await HazirAsync(acilis: 10);
        var gonderim = Guid.NewGuid();

        var girilen = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
            await OkuAsync<LeaveRequestDto>(await izinler.GirDeneAsync(BayramHaftasi, gonderim))));
        var talep = girilen.DistinctBy(t => t.Id).Should().ContainSingle().Which;
        (await SorunAsync(await izinler.GirDeneAsync(BayramHaftasi with { Note = "başka" }, gonderim))).Code.Should().Be("already_submitted");

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => izinler.OnaylaAsync(talep)));
        var onayli = (await izinler.OkuAsync()).Requests.Single();
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => izinler.IptalAsync(onayli)));

        var duzeltme = Duzeltme("2026-02-02", 2);
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => izinler.HareketDeneAsync(duzeltme, gonderim)));
        (await SorunAsync(await izinler.HareketDeneAsync(duzeltme with { Days = 3 }, gonderim))).Code.Should().Be("already_submitted");

        (await izinler.HesapAsync()).Entries.Where(e => e.Kind != null).Select(e => (e.Kind, e.Days)).Should().BeEquivalentTo(
            [(LeaveMovementKind.Opening, 10m), (LeaveMovementKind.Adjustment, 2m), (LeaveMovementKind.Usage, -3.5m), (LeaveMovementKind.UsageReversal, 3.5m)]);
    }

    /// <summary>Bir sekmede onay, ötekinde ret: ilk gelen yazılır, ikincisi güncel duruma bakmaya çağrılır.</summary>
    [Fact]
    public async Task AyniAndaOnayVeRet_YalnizBiriYazilir()
    {
        var izinler = await HazirAsync(acilis: 10);
        var talep = await izinler.GirAsync(BayramHaftasi);

        var yanitlar = await Task.WhenAll(izinler.OnaylaDeneAsync(talep), izinler.KapatDeneAsync(talep, "ret"));

        yanitlar.Select(y => (int)y.StatusCode).Order().Should().Equal(200, 409);
        var son = (await izinler.OkuAsync()).Requests.Single();
        (await izinler.HesapAsync()).Entries.Count(e => e.Kind == LeaveMovementKind.Usage)
            .Should().Be(son.Status == LeaveRequestStatus.Approved ? 1 : 0);
        (await SorunAsync(await izinler.KapatDeneAsync(talep, "iptal"))).Code.Should().Be("record_changed", "eski sürümle iptal edilemez");
    }

    /// <summary>İki izin aynı anda onaylanırsa ikisi de aynı bakiyeden verilmemeli.</summary>
    [Fact]
    public async Task AyniAndaIkiOnay_AyniBakiyeyiPaylasamaz()
    {
        var izinler = await HazirAsync(acilis: 5);
        var talepler = new[] { await izinler.GirAsync(IzinKarti("2026-01-02", "2026-01-02")), await izinler.GirAsync(IzinKarti("2026-01-12", "2026-01-16")) };
        await izinler.HareketDeneAsync(Duzeltme("2026-01-05", -14));

        var yanitlar = await Task.WhenAll(talepler.Select(t => izinler.OnaylaDeneAsync(t)));

        yanitlar.Select(y => (int)y.StatusCode).Order().Should().Equal(200, 409);
    }

    /// <summary>Kabul ölçütü: bakiye çalışma dönemine bağlıdır; yeniden işe alınanın eski dönemi olduğu gibi kalır.</summary>
    [Fact]
    public async Task YenidenIseAlinanin_EskiDonemiDegismez_YeniIzinYeniDonemdenDuser()
    {
        var izinler = await HazirAsync(acilis: 10);
        await izinler.OnaylaAsync(await izinler.GirAsync(IzinKarti("2026-02-02", "2026-02-06")));
        var kart = await izinler.KartAsync();
        var ayrilan = await OkuAsync<Application.Features.Personnel.EmployeeDto>(
            await izinler.KartiDuzeltAsync(kart, kart.Employee with { TerminationDate = Tarih("2026-03-31") }));
        var eski = await izinler.HesapAsync();
        eski.Available.Should().Be(10 + 14 - 5, "altı ocakta bir yılı doldu");

        (await izinler.YenidenIseAlAsync(ayrilan, kart.Employee with { HireDate = Tarih("2026-06-01") }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        await izinler.OnaylaAsync(await izinler.GirAsync(BayramHaftasi), avans: true);

        var hesaplar = (await izinler.OkuAsync()).Accounts;
        hesaplar.Select(h => h.Start).Should().Equal(Tarih("2026-06-01"), Tarih("2025-01-06"));
        hesaplar[1].Should().BeEquivalentTo(eski);
        hesaplar[0].Entries.Where(e => e.Kind != null).Should().ContainSingle().Which.Days.Should().Be(-3.5m);
        await AlanHatasiAsync(await izinler.GirDeneAsync(IzinKarti("2026-04-10", "2026-04-13")), "Leave.StartDate");
        await AlanHatasiAsync(await izinler.GirDeneAsync(IzinKarti("2026-03-30", "2026-04-02")), "Leave.StartDate");
    }

    /// <summary>Tarih düzeltmesi izni dönemin dışında bırakırsa bakiye sessizce değişirdi.</summary>
    [Fact]
    public async Task PersonelTarihi_GirilmisIzniVeAcilisiDisaridaBirakamaz()
    {
        var izinler = await HazirAsync(acilis: 10);
        var talep = await izinler.GirAsync(BayramHaftasi);
        var kart = await izinler.KartAsync();
        var (erkenCikis, gecGiris) = (kart.Employee with { TerminationDate = Tarih("2026-10-30") }, kart.Employee with { HireDate = Tarih("2026-01-05") });

        (await SorunAsync(await izinler.KartiDuzeltAsync(kart, erkenCikis))).Code.Should().Be("leaves_outside_employment");
        await izinler.IptalAsync(talep);
        (await izinler.KartiDuzeltAsync(kart, erkenCikis)).StatusCode.Should().Be(HttpStatusCode.OK, "iptal edilen izin engel değildir");

        kart = await izinler.KartAsync();
        (await SorunAsync(await izinler.KartiDuzeltAsync(kart, gecGiris, tarihYanlisti: true))).Code.Should().Be("leaves_outside_employment");
        await izinler.HareketDeneAsync(Duzeltme("2025-12-31", -10));
        (await izinler.KartiDuzeltAsync(kart, gecGiris, tarihYanlisti: true)).StatusCode.Should().Be(HttpStatusCode.OK, "tersi yazılmış açılış engel değildir");
    }

    [Fact]
    public async Task Acilis_DonemdeTektir_OncekiKayitlarlaCelisemez()
    {
        var izinler = await HazirAsync(acilis: null);
        await izinler.HareketDeneAsync(Duzeltme("2026-01-15", 1));
        var talep = await izinler.GirAsync(IzinKarti("2026-01-08", "2026-01-09"));
        await AlanHatasiAsync(await izinler.HareketDeneAsync(Acilis("2026-01-10")), "Movement.Date");
        await izinler.IptalAsync(talep);
        await AlanHatasiAsync(await izinler.HareketDeneAsync(Acilis("2026-01-20")), "Movement.Date");

        (await izinler.HareketDeneAsync(Acilis("2026-01-10"))).StatusCode.Should().Be(HttpStatusCode.OK);

        (await izinler.HareketDeneAsync(Acilis("2026-01-05"))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AlanHatasiAsync(await izinler.HareketDeneAsync(Duzeltme("2026-01-09", 1)), "Movement.Date");
        await AlanHatasiAsync(await izinler.GirDeneAsync(IzinKarti("2026-01-10", "2026-01-13")), "Leave.StartDate");
        await AlanHatasiAsync(await izinler.HareketDeneAsync(Duzeltme("2024-12-31", 1)), "Movement.Date");
        await izinler.GirAsync(IzinKarti("2026-01-10", "2026-01-11", "sick"));
        await izinler.GirAsync(IzinKarti("2026-01-12", "2026-01-13"));
    }

    /// <summary>Son çalışma gününe yazılan açılışın sonrası yoktur; bugüne yazılanınki de yarına kadar yazılamaz.</summary>
    [Fact]
    public async Task YanlisAcilis_YazildigiGunDuzeltilir()
    {
        var izinler = await HazirAsync(acilis: null);
        var kart = await izinler.KartAsync();
        await izinler.KartiDuzeltAsync(kart, kart.Employee with { TerminationDate = Tarih("2026-11-30") });
        await izinler.AcilisAsync("2026-11-30", 21);

        (await izinler.HareketDeneAsync(Duzeltme("2026-11-30", -9))).StatusCode.Should().Be(HttpStatusCode.OK);

        (await izinler.HesapAsync()).Available.Should().Be(12);
    }

    /// <summary>
    /// Açılışın tersi başka bir güne yazılırsa çift, ayrılışla yeniden işe girişin arasında bölünür ve yarısı yeni
    /// döneme kayardı.
    /// </summary>
    [Fact]
    public async Task DonemDisindaKalanAcilis_AyniGunSifirlanir_YeniDonemeKaymaz()
    {
        var izinler = await HazirAsync(acilis: 10);
        var kart = await izinler.KartAsync();
        var ayrilis = kart.Employee with { TerminationDate = Tarih("2025-11-30") };
        await izinler.HareketDeneAsync(Duzeltme("2026-02-02", -10));

        var sorun = await SorunAsync(await izinler.KartiDuzeltAsync(kart, ayrilis));
        sorun.Code.Should().Be("leaves_outside_employment", "toplam sıfır ama günler ayrı ayrı sıfır değil");
        sorun.Title.Should().Contain("aynı güne");

        await izinler.HareketDeneAsync(Duzeltme("2026-02-02", 10));
        await izinler.HareketDeneAsync(Duzeltme("2025-12-31", -10));
        var ayrilan = await OkuAsync<Application.Features.Personnel.EmployeeDto>(await izinler.KartiDuzeltAsync(kart, ayrilis));
        (await izinler.YenidenIseAlAsync(ayrilan, kart.Employee with { HireDate = Tarih("2026-01-15") }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var hesaplar = (await izinler.OkuAsync()).Accounts;
        hesaplar[0].Entries.Where(e => e.Kind != null).Sum(e => e.Days).Should().Be(0, "yeni döneme düşen çift birbirini götürür");
        hesaplar[1].Entries.Should().BeEmpty();
        hesaplar[0].Entries.Where(e => e.Kind == null).Should().OnlyContain(e => e.Balance == 14 || e.ServiceYear > 1);
    }

    [Fact]
    public async Task SayilamayanIzin_NedeniyleReddedilir()
    {
        var izinler = await IzinlerAsync();
        (await AlanHatasiAsync(await izinler.GirDeneAsync(BayramHaftasi), "Leave.StartDate")).Should().Contain("çalışma düzeni");
        await izinler.DuzenYazAsync(DuzenGunu, Hafta());

        (await AlanHatasiAsync(await izinler.GirDeneAsync(IzinKarti("2032-01-05", "2032-01-06")), "Leave.StartDate")).Should().Contain("2025-2031");
        (await AlanHatasiAsync(await izinler.GirDeneAsync(IzinKarti("2026-10-31", "2026-11-01")), "Leave.EndDate")).Should().Contain("tatil");
        await AlanHatasiAsync(await izinler.GirDeneAsync(new LeaveDetails { Type = "yok" }), "Leave.Type", "Leave.StartDate", "Leave.EndDate");
    }

    /// <summary>Kabul ölçütü: düzen değişince eski izin değişmez; bekleyen izin yeni düzenle sayılır.</summary>
    [Fact]
    public async Task DuzenDegisince_OnayliIzinAyniKalir_IptaldeDusulenAynenDoner()
    {
        var izinler = await HazirAsync(acilis: 10);
        var once = (await izinler.HesapAsync()).Available;
        var onayli = await izinler.OnaylaAsync(await izinler.GirAsync(BayramHaftasi));
        await izinler.GirAsync(IzinKarti("2026-06-01", "2026-06-07"));

        var duzen = (await izinler.DuzenlerAsync()).Single();
        (await izinler.DuzenYazAsync(DuzenGunu, Hafta(DayKind.Off), duzen.Version)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await izinler.OkuAsync()).Requests.Select(r => r.Days).Should().Equal([3.5m, 6m], "çalışılmayan cumartesi artık sayılır");
        await izinler.IptalAsync(onayli);
        (await izinler.HesapAsync()).Available.Should().Be(once);
    }

    [Fact]
    public async Task CalismaDuzeni_EklenirDuzeltilirSilinir_BaskasininDegisikligiEzilmez()
    {
        var izinler = await IzinlerAsync();
        var ilk = await OkuAsync<WorkPatternDto>(await izinler.DuzenYazAsync(DuzenGunu, Hafta()));
        ilk.Days.Should().Equal(Hafta(), "hafta pazartesiden başlar");
        (await izinler.DuzenYazAsync(DuzenGunu, Hafta())).StatusCode.Should().Be(HttpStatusCode.OK, "yinelenen istek çakışma değildir");
        await izinler.DuzenYazAsync(Tarih("2026-07-01"), Hafta(DayKind.Off));

        (await SorunAsync(await izinler.DuzenYazAsync(DuzenGunu, Hafta(DayKind.Off)))).Code.Should().Be("record_changed", "var olan düzen görülmeden ezilmez");
        var duzelen = await OkuAsync<WorkPatternDto>(await izinler.DuzenYazAsync(DuzenGunu, Hafta(DayKind.Off), ilk.Version));
        (await SorunAsync(await izinler.DuzenYazAsync(DuzenGunu, Hafta(), ilk.Version))).Code.Should().Be("record_changed");
        (await izinler.DuzenlerAsync()).Select(d => d.EffectiveFrom).Should().Equal(Tarih("2026-07-01"), DuzenGunu);

        (await izinler.DuzenYazAsync(DuzenGunu, Hafta()[..6], duzelen.Version)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await izinler.DuzenSilAsync(DuzenGunu)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await izinler.DuzenSilAsync(DuzenGunu)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await izinler.DuzenlerAsync()).Should().ContainSingle();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 6).Select(no =>
            izinler.DuzenYazAsync(DuzenGunu, Hafta(no % 2 == 0 ? DayKind.Off : DayKind.WeeklyRest))));
        yanitlar.Select(y => (int)y.StatusCode).Should().OnlyContain(kod => kod == 200 || kod == 409).And.Contain(200).And.Contain(409);
    }

    /// <summary>Kabul ölçütü: aynı firmada biri cumartesi çalışır, öteki çalışmaz; herkesin izni kendi düzeniyle sayılır.</summary>
    [Fact]
    public async Task KisininKendiDuzeni_YalnizOnunIznineIsler()
    {
        var ayse = await HazirAsync(acilis: 10);
        var burak = await ayse.PersonelEkleAsync(ad: "Burak");
        (await burak.KisiDuzeniYazAsync(DuzenGunu, Hafta(DayKind.Off))).StatusCode.Should().Be(HttpStatusCode.OK);

        (await ayse.GirAsync(BayramHaftasi)).Days.Should().Be(3.5m);
        (await burak.GirAsync(BayramHaftasi)).Days.Should().Be(4.5m);
        (await ayse.FirmaninIzinleriAsync()).Items.Select(i => (i.EmployeeId, i.Request.Days)).Should().BeEquivalentTo(
            [(ayse.Personel, 3.5m), (burak.Personel, 4.5m)]);
        (await ayse.BakiyelerAsync()).Items.Select(b => b.PendingDays).Should().Equal(3.5m, 4.5m);

        (await ayse.DuzenlerAsync()).Should().ContainSingle("kişinin düzeni firmanınkine karışmaz").Which.Days.Should().Equal(Hafta());
        (await burak.KisiDuzenleriAsync()).Should().ContainSingle().Which.Days.Should().Equal(Hafta(DayKind.Off));
        (await ayse.KisiDuzenleriAsync()).Should().BeEmpty();
        (await (ayse with { Personel = 9_999 }).KisiDuzeniYazAsync(DuzenGunu, Hafta())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FirmaListeleri_SayfalanirVeSuzulur_AyrilanBakiyelerdeGorunmez()
    {
        var ayse = await HazirAsync(acilis: 10);
        var burak = await ayse.PersonelEkleAsync(ad: "Burak");
        var ayrilan = await ayse.PersonelEkleAsync("2024-01-08", "Can");
        var kart = await ayrilan.KartAsync();
        await ayrilan.KartiDuzeltAsync(kart, kart.Employee with { TerminationDate = Tarih("2026-06-30") });
        await ayse.GirAsync(BayramHaftasi);
        await burak.OnaylaAsync(await burak.GirAsync(IzinKarti("2026-05-04", "2026-05-08")));

        (await ayse.FirmaninIzinleriAsync()).Items.Select(i => i.FirstName).Should().Equal("Ayşe", "Burak");
        (await ayse.FirmaninIzinleriAsync("?status=Approved")).Items.Should().ContainSingle().Which.EmployeeId.Should().Be(burak.Personel);
        (await ayse.FirmaninIzinleriAsync("?page=2&pageSize=1")).Should().BeEquivalentTo(new { Total = 2, Page = 2, PageSize = 1 });

        var bakiyeler = await ayse.BakiyelerAsync();
        bakiyeler.Items.Select(b => (b.FirstName, b.PendingDays, b.LacksOpening)).Should().Equal(
            [("Ayşe", 3.5m, false), ("Burak", 0m, true)], "bir yılını kayıttan önce dolduranın açılışı sorulur");
        (await ayse.BakiyelerAsync("?page=2&pageSize=1")).Items.Should().ContainSingle().Which.FirstName.Should().Be("Burak");
    }

    /// <summary>
    /// İzin türü ve notlar sağlık bilgisi taşıyabilir. Veritabanında şifrelidir; bütün düzeyler açık günlükte başarılı,
    /// reddedilen ve beklenmedik hatayla biten isteklerin hiçbirinde görünmez.
    /// </summary>
    [Fact]
    public async Task TurVeNotlar_VeritabanindaSifreli_GunlugeVeHataYanitinaDusmez()
    {
        var gunluk = new Gunluk();
        var izinler = await HazirAsync(acilis: 10);
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s =>
            {
                s.AddSingleton<ILogEventSink>(gunluk);
                s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(new KomutuDegistiren("[Status] = @p0", "SELECT 1/0")));
            });
        var izlenen = izinler with { Uygulama = uygulama };
        var rapor = IzinKarti("2026-06-01", "2026-06-10", "sick") with { Note = "Bel fıtığı" };

        var talep = await izlenen.GirAsync(rapor);
        await izlenen.OkuAsync();
        await izlenen.FirmaninIzinleriAsync();
        await izlenen.HareketDeneAsync(Duzeltme("2026-02-02", 1) with { Note = "Doğum sonrası" });
        HttpResponseMessage[] hatalar =
        [
            await izlenen.GirDeneAsync(rapor),
            await izlenen.GirDeneAsync(rapor with { EndDate = null }),
            await izlenen.KapatDeneAsync(talep with { Version = [1] }, "iptal", "Bel ameliyatı"),
        ];
        hatalar.Select(h => (int)h.StatusCode).Should().Equal(409, 400, 409);
        await izinler.KapatDeneAsync(talep, "iptal", "Bel ameliyatı");

        string[] gizliler = ["\"sick\"", "=sick", "'sick'", "Bel fıtığı", "Bel ameliyatı", "Doğum sonrası"];
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [LeaveRequests]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();

        var satir = await TestSunucusu.OkuAsync<string>(izinler.Firma.DatabaseName,
            "SELECT CONCAT((SELECT * FROM LeaveRequests FOR JSON PATH), (SELECT * FROM LeaveMovements FOR JSON PATH))");
        // Kısa ve düz harfli parça aranmaz: şifreli metnin içinde rastgele de çıkabilir.
        satir.Should().Contain("TypeProtected").And.NotContainAny("\"sick\"", "Bel fıtığı", "Bel ameliyatı", "Doğum");
        (await izinler.OkuAsync()).Requests.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Leave = rapor, Reason = "Bel ameliyatı" });
    }

    /// <summary>Anahtarı kaybolan kayıt listeyi düşürmez, okunamadığı belli olur.</summary>
    [Fact]
    public async Task SifresiAcilamayanKayit_IsaretliGelir()
    {
        var izinler = await HazirAsync(acilis: 10);
        await izinler.GirAsync(BayramHaftasi);
        await izinler.GirAsync(IzinKarti("2026-06-01", "2026-06-02"));
        await TestSunucusu.CalistirAsync(
            izinler.Firma.DatabaseName, "UPDATE LeaveRequests SET TypeProtected = N'bozuk' WHERE StartDate = '2026-10-26'");

        (await izinler.OkuAsync()).Requests.Select(r => (r.Unreadable, r.Leave.Type)).Should().Equal((true, null), (false, "annual"));
        (await izinler.FirmaninIzinleriAsync()).Total.Should().Be(2);
    }

    private static LeaveAdjustment Acilis(string gun) => new() { Kind = LeaveMovementKind.Opening, Date = Tarih(gun), Days = 10 };

    private static LeaveAdjustment Duzeltme(string gun, decimal gunSayisi) =>
        new() { Kind = LeaveMovementKind.Adjustment, Date = Tarih(gun), Days = gunSayisi, Note = "Deneme" };

    private static async Task<string> AlanHatasiAsync(HttpResponseMessage yanit, params string[] alanlar)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var hatalar = (await SorunAsync(yanit)).Errors!;
        hatalar.Keys.Should().BeEquivalentTo(alanlar);
        return hatalar.Values.First()[0];
    }

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<Izinler> IzinlerAsync()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        return await new Izinler(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token, 0).PersonelEkleAsync();
    }

    /// <summary>Düzeni yazılmış firmada, 31 Aralık 2025 açılışı girilmiş bir personel.</summary>
    private async Task<Izinler> HazirAsync(decimal? acilis)
    {
        var izinler = await IzinlerAsync();
        (await izinler.DuzenYazAsync(DuzenGunu, Hafta())).StatusCode.Should().Be(HttpStatusCode.OK);
        if (acilis is { } kalan)
        {
            await izinler.AcilisAsync("2025-12-31", kalan);
        }

        return izinler;
    }

    private async Task<(Izinler Yetkili, Izinler Musavir)> IkiRolAsync()
    {
        var yetkili = await IzinlerAsync();
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(yetkili.Firma.Id, eposta);
        return (yetkili, yetkili with { Token = token });
    }

    private async Task<Izinler> MusavirinFirmasiAsync(string ad, string eposta, string token)
    {
        var firma = await fikstur.KuruluFirmaAsync(ad);
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        return await new Izinler(fikstur, firma, token, 0).PersonelEkleAsync();
    }
}
