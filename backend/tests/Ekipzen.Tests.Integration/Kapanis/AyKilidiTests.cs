using System.Net;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Ekipzen.Tests.Integration.EkKazanc.Hesaplar;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Kapanis.Kapanislar;
using static Ekipzen.Tests.Integration.Puantaj.Puantajlar;

namespace Ekipzen.Tests.Integration.Kapanis;

/// <summary>Kabul ölçütü: kapanan ayı değiştirebilecek her yazma yolu kapalıdır, ötekiler açıktır; ay açılınca hepsi yeniden çalışır.</summary>
public sealed class AyKilidiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    [Fact]
    public async Task KapaliAyiDegistirenHerYol_Reddedilir_AcilincaYazilir()
    {
        var ayse = await HazirAsync(fikstur);
        var burak = await ayse.PersonelAsync("Burak");
        var (hesap, puantaj, izin) = (ayse.Hesap, ayse.Puantaj, ayse.Izin);
        var mesai = await puantaj.YazAsync(Calisma("2026-11-10", 60));
        var eksik = await puantaj.YazAsync(Eksik("2026-11-12"));
        var onayli = await izin.OnaylaAsync(await izin.GirAsync(IzinKarti("2026-11-03", "2026-11-04", "unpaid")));
        var rapor = await puantaj.RaporAsync("2026-10-29", "2026-11-02");
        (await izin.KisiDuzeniYazAsync(Tarih("2026-02-01"), Hafta())).EnsureSuccessStatusCode();
        await TamamAsync(hesap.KuralYazAsync(firma: true, "2026-01", null, (PayItem.DailyMeal, 100m)));
        await TamamAsync(hesap.KuralYazAsync(firma: false, "2026-01", null, (PayItem.Overtime, 2m)));
        var kisiKurali = (await hesap.KurallarAsync(firma: false)).Rules.Single();
        var firmaKurali = (await hesap.KurallarAsync(firma: true)).Rules.Single();
        var ucret = (await hesap.UcretlerAsync()).Single();
        var durum = await ayse.DurumAsync("2025-01");
        var duzen = (await izin.DuzenlerAsync()).Single();
        var kapanis = await ayse.KapatAsync();
        var once = await puantaj.AyAsync(2026, 11);

        // Sıra, ay açıldıktan sonra hepsi art arda çalışabilsin diye böyledir: önce eklemeler, sonra düzeltmeler, en son silmeler.
        (string Ad, Func<Task<HttpResponseMessage>> Yaz)[] yollar =
        [
            ("fazla çalışma", () => puantaj.YazDeneAsync(Calisma("2026-11-11", 60))),
            ("sonraki aya sarkan eksik gün", () => puantaj.YazDeneAsync(Eksik("2026-11-30", "2026-12-01"))),
            ("yemek günü", () => puantaj.YazDeneAsync(Yemek("2026-11-01", "2026-11-30", 15))),
            ("kaydı düzeltme", () => puantaj.YazDeneAsync(Calisma("2026-11-10", 90), yerine: mesai)),
            ("kaydı başka aya taşıma", () => puantaj.YazDeneAsync(Eksik("2026-12-02"), yerine: eksik)),
            ("istirahat raporu", () => puantaj.RaporDeneAsync("2026-11-23", "2026-11-24")),
            ("izin talebi", () => izin.GirDeneAsync(IzinKarti("2026-11-26", "2026-11-27", "unpaid"))),
            ("onaylı izni iptal", () => izin.KapatDeneAsync(onayli, "iptal")),
            ("raporu iptal", () => izin.KapatDeneAsync(rapor, "iptal")),
            ("kişinin düzeni", () => izin.KisiDuzeniYazAsync(Tarih("2026-11-15"), Hafta(DayKind.Off))),
            ("kişinin yıllar önce başlayan düzeni", () => izin.KisiDuzeniYazAsync(Tarih("2026-03-01"), Hafta(DayKind.Off))),
            ("firmanın düzeni", () => izin.DuzenYazAsync(Tarih("2026-11-30"), Hafta(DayKind.Off))),
            ("firmanın düzenini düzeltme", () => izin.DuzenYazAsync(DuzenGunu, Hafta(DayKind.Off), duzen.Version)),
            ("firmanın kuralı", () => hesap.KuralYazAsync(firma: true, "2026-11", null, (PayItem.DailyMeal, 150m))),
            ("firmanın kuralını düzeltme", () => hesap.KuralYazAsync(true, "2026-01", firmaKurali.Version, (PayItem.DailyMeal, 120m))),
            ("kişinin kuralı", () => hesap.KuralYazAsync(firma: false, "2026-05", null, (PayItem.Overtime, 2.5m))),
            ("ücret", () => hesap.UcretYazAsync("2026-10", 50_000m)),
            ("ücreti düzeltme", () => hesap.UcretYazAsync("2025-01", 46_000m, surum: ucret.Version)),
            ("sigorta durumu", () => ayse.DurumYazAsync("2026-11", Durum with { Incentive = "14857" })),
            ("firmanın kuralını silme", async () => await hesap.KuralSilAsync(true, (await hesap.KurallarAsync(true)).Rules[0])),
            ("kişinin kuralını silme", () => hesap.KuralSilAsync(false, kisiKurali)),
            ("ücreti silme", async () => await hesap.UcretSilAsync((await hesap.UcretlerAsync())[0])),
            ("sigorta durumunu silme", () => ayse.DurumSilAsync(durum)),
            ("firmanın düzenini silme", async () => await izin.DuzenSilAsync((await izin.DuzenlerAsync())[0].EffectiveFrom)),
            ("işe girişi düzeltme", () => KartAsync(burak, "2026-11-05", null, tarihYanlisti: true)),
            ("ayrılış", () => KartAsync(burak, "2026-11-05", "2026-11-28")),
        ];
        foreach (var (ad, yaz) in yollar)
        {
            var yanit = await yaz();
            yanit.StatusCode.Should().Be(HttpStatusCode.Conflict, $"{ad}: {await yanit.Content.ReadAsStringAsync()}");
            var sorun = await SorunAsync(yanit);
            sorun.Code.Should().Be("month_closed", ad);
            sorun.Title.Should().StartWith("Kasım 2026 kapatılmış.", ad);
        }

        (await puantaj.AyAsync(2026, 11)).Should().BeEquivalentTo(once);
        await ayse.GeriAcAsync(kapanis);
        foreach (var (ad, yaz) in yollar)
        {
            var yanit = await yaz();
            yanit.IsSuccessStatusCode.Should().BeTrue($"{ad}: {await yanit.Content.ReadAsStringAsync()}");
        }
    }

    /// <summary>Kilit yalnız kapalı ayı tutar: sonraki ayın kayıtları ve ondan başlayan kurallar yazılır, kapalı ay aynı kalır.</summary>
    [Fact]
    public async Task KapaliAyiDegistirmeyenYazmalar_Yazilir_AyAyniKalir()
    {
        var ayse = await HazirAsync(fikstur);
        await TamamAsync(ayse.Hesap.UcretYazAsync("2026-12", 60_000m));
        await ayse.KapatAsync();
        var once = (await ayse.Puantaj.AyAsync(2026, 11), await ayse.Hesap.HesapAsync(2026, 11));

        await ayse.Puantaj.YazAsync(Calisma("2026-12-08", 60));
        await ayse.Puantaj.YazAsync(Calisma("2026-10-13", 60));
        await ayse.Izin.OnaylaAsync(await ayse.Izin.GirAsync(IzinKarti("2026-12-01", "2026-12-02", "unpaid")));
        (await ayse.Izin.DuzenYazAsync(Tarih("2026-12-01"), Hafta(DayKind.Off))).EnsureSuccessStatusCode();
        (await ayse.Izin.KisiDuzeniYazAsync(Tarih("2026-12-01"), Hafta(DayKind.Off))).EnsureSuccessStatusCode();
        await TamamAsync(ayse.Hesap.KuralYazAsync(firma: true, "2026-12", null, (PayItem.Overtime, 2m)));
        await TamamAsync(ayse.Hesap.KuralYazAsync(firma: false, "2026-12", null, (PayItem.Overtime, 3m)));
        await TamamAsync(ayse.Hesap.UcretSilAsync((await ayse.Hesap.UcretlerAsync())[0]));
        await TamamAsync(ayse.DurumYazAsync("2026-12", Durum with { Incentive = "14857" }));
        await ayse.CikisYazAsync("2026-12-15");
        await ayse.CikipDonsunAsync("2026-12-15", "2026-12-21");

        (await ayse.Puantaj.AyAsync(2026, 11), await ayse.Hesap.HesapAsync(2026, 11)).Should().BeEquivalentTo(once);
        (await ayse.AyAsync()).LaterChanges.Should().BeEmpty();
    }

    /// <summary>Süren kayıt, aynı sahibin sonraki kaydına kadar işler: ondan önce kapanan ay yoksa geçmişe de yazılabilir.</summary>
    [Fact]
    public async Task ArayaYazilanKayit_YalnizKapaliAyaDegiyorsaReddedilir()
    {
        var ayse = await HazirAsync(fikstur);
        await TamamAsync(ayse.Hesap.UcretYazAsync("2026-06", 50_000m));
        await ayse.KapatAsync();

        await TamamAsync(ayse.Hesap.UcretYazAsync("2026-02", 47_000m));
        await ReddedilirAsync(ayse.Hesap.UcretYazAsync("2026-07", 55_000m), HttpStatusCode.Conflict, "month_closed");
        (await ayse.Hesap.HesapAsync(2026, 11)).Wage!.Amount.Should().Be(50_000m);
    }

    /// <summary>
    /// Kabul ölçütü: ayın son günü ayrılan ve ilk günü giren, ayın çalışılan günlerini değiştirmez; ama çıkışı ve girişi o
    /// ayın kaydıdır, ay kapanınca değişmez.
    /// </summary>
    [Fact]
    public async Task AyinIlkVeSonGunu_KapaliAydaDegismez()
    {
        var ayse = await HazirAsync(fikstur);
        var ayrilan = await ayse.PersonelAsync("Burak");
        await ayrilan.CikisYazAsync("2026-11-30", "04");
        var giren = await ayse.PersonelAsync("Ceren", "2026-11-01");
        var donen = await ayse.PersonelAsync("Deniz");
        await donen.CikisYazAsync("2026-11-30");
        var kapanis = await ayse.KapatAsync();
        (string Ad, Func<Task<HttpResponseMessage>> Yaz)[] yollar =
        [
            ("ayrılış", () => KartAsync(ayse, "2025-01-06", "2026-11-30")),
            ("ayrılışı silme", () => KartAsync(ayrilan, "2025-01-06", null, tarihYanlisti: true)),
            ("ayrılışı ileri alma", () => KartAsync(donen, "2025-01-06", "2026-12-04", tarihYanlisti: true)),
            ("girişi önceki aya alma", () => KartAsync(giren, "2026-10-15", null, tarihYanlisti: true)),
        ];

        foreach (var (ad, yaz) in yollar)
        {
            var yanit = await yaz();
            yanit.StatusCode.Should().Be(HttpStatusCode.Conflict, ad);
            (await SorunAsync(yanit)).Code.Should().Be("month_closed", ad);
        }

        var ay = await ayse.AyAsync();
        ay.LaterChanges.Should().BeEmpty();
        ay.Movements.Select(h => (h.Person.FirstName, h.HiredOn, h.LeftOn)).Should().Equal(
            ("Burak", null, Tarih("2026-11-30")), ("Ceren", Tarih("2026-11-01"), null), ("Deniz", null, Tarih("2026-11-30")));

        await ayse.GeriAcAsync(kapanis);
        foreach (var (ad, yaz) in yollar)
        {
            var yanit = await yaz();
            yanit.IsSuccessStatusCode.Should().BeTrue($"{ad}: {await yanit.Content.ReadAsStringAsync()}");
        }
    }

    /// <summary>Kapalı ayın son günü ayrılmış kişi ertesi gün yeniden işe alınabilir: ayın çıkışı aynı kalır.</summary>
    [Fact]
    public async Task AySonundaAyrilan_SonrakiAyYenidenIseAlinir()
    {
        var ayse = await HazirAsync(fikstur);
        await ayse.CikisYazAsync("2026-11-30");
        await ayse.KapatAsync();

        await ayse.CikipDonsunAsync("2026-11-30", "2026-12-01");

        var ay = await ayse.AyAsync();
        ay.LaterChanges.Should().BeEmpty();
        ay.Movements.Should().ContainSingle().Which.LeftOn.Should().Be(Tarih("2026-11-30"));
    }

    /// <summary>
    /// Yalnız açık ayları değiştiren giriş düzeltmesi kaydedilir. Donmuş kayıtta eski tarih kalır, kapanış ekranı bunu ve
    /// aynı kişide sonradan değişenleri söyler.
    /// </summary>
    [Fact]
    public async Task AcikAylardakiGirisDuzeltmesi_KapaliAydaSoylenir()
    {
        var ayse = await HazirAsync(fikstur);
        await ayse.KapatAsync();
        var once = await ayse.Puantaj.AyAsync(2026, 11);

        (await KartAsync(ayse, "2026-08-10", null, tarihYanlisti: true)).EnsureSuccessStatusCode();
        (await ayse.AyAsync()).LaterChanges.Select(d => d.Change).Should().Equal(LaterChange.HireDateChanged);
        var kart = await ayse.Izin.KartAsync();
        (await ayse.Izin.KartiDuzeltAsync(kart, kart.Employee with { WorkType = WorkType.PartTime })).EnsureSuccessStatusCode();

        (await ayse.AyAsync()).LaterChanges.Select(d => d.Change).Should().Equal(LaterChange.HireDateChanged, LaterChange.WorkTypeChanged);
        (await ayse.Puantaj.AyAsync(2026, 11)).Totals.Should().BeEquivalentTo(once.Totals);
    }

    /// <summary>Kapanan ayda olmayan kişinin tarihleri ve kayıtları serbesttir; o ayı çalışılmış yapan değişiklik değildir.</summary>
    [Fact]
    public async Task DonmusAydaOlmayanKisi_KayitlariYazilir_AyaSokulamaz()
    {
        var ayse = await HazirAsync(fikstur);
        var burak = await ayse.PersonelAsync("Burak", "2025-01-06");
        await burak.CikisYazAsync("2026-10-20");
        await ayse.KapatAsync();
        var sonradan = await ayse.PersonelAsync("Ceren", "2026-11-02");

        await TamamAsync(burak.Hesap.UcretYazAsync("2026-09", 48_000m));
        (await burak.Izin.KisiDuzeniYazAsync(Tarih("2026-09-01"), Hafta(DayKind.Off))).EnsureSuccessStatusCode();
        (await KartAsync(burak, "2025-01-06", "2026-10-25")).EnsureSuccessStatusCode();
        await ReddedilirAsync(KartAsync(burak, "2025-01-06", "2026-11-05"), HttpStatusCode.Conflict, "month_closed");
        var kart = await burak.Izin.KartAsync();
        foreach (var (donus, durum) in new[] { ("2026-11-20", HttpStatusCode.Conflict), ("2026-12-01", HttpStatusCode.OK) })
        {
            (await burak.Izin.YenidenIseAlAsync(kart, kart.Employee with { HireDate = Tarih(donus), TerminationDate = null, TerminationReason = null }))
                .StatusCode.Should().Be(durum, donus);
        }

        await TamamAsync(sonradan.Hesap.UcretYazAsync("2026-11", 40_000m));
        (await KartAsync(sonradan, "2026-11-09", null, tarihYanlisti: true)).EnsureSuccessStatusCode();
        await ReddedilirAsync(sonradan.Puantaj.YazDeneAsync(Calisma("2026-11-10", 60)), HttpStatusCode.Conflict, "month_closed");
    }

    /// <summary>
    /// Kabul ölçütü: birçok kişiye birden yazan işlemde her kişinin kartı ayrı denetlenir; birinin değişikliği kapalı aya
    /// değiyorsa hiçbiri yazılmaz.
    /// </summary>
    [Fact]
    public async Task BirdenCokKisininKarti_BiriKapaliAyaDegerse_HicbiriYazilmaz()
    {
        var (ayse, burak) = await KapaliAydaIkiKisiAsync();
        var (serbest, yasak) = (Tarih("2026-12-04"), Tarih("2026-11-28"));

        foreach (var (aysenin, buragin) in new[] { (serbest, yasak), (yasak, serbest) })
        {
            await YazAsync(aysenin, buragin).Should().ThrowAsync<ConflictException>().WithMessage("Kasım 2026 kapatılmış.*");
            foreach (var kisi in new[] { ayse, burak })
            {
                (await kisi.Izin.KartAsync()).Employee.TerminationDate.Should().BeNull();
            }
        }

        await YazAsync(serbest, serbest).Should().NotThrowAsync();

        Func<Task> YazAsync(DateOnly aysenin, DateOnly buragin) => () => TopluYazAsync(ayse, async db =>
        {
            (await db.Set<Employee>().SingleAsync(e => e.Id == ayse.Izin.Personel)).TerminationDate = aysenin;
            (await db.Set<Employee>().SingleAsync(e => e.Id == burak.Izin.Personel)).TerminationDate = buragin;
        });
    }

    /// <summary>Kabul ölçütü: her kayıt kendi kişisinin sonraki kaydına göre denetlenir; birinin sonraki kaydı ötekini serbest bırakmaz.</summary>
    [Fact]
    public async Task BirdenCokKayit_BiriKapaliAyaDegerse_HicbiriYazilmaz()
    {
        var (ayse, burak) = await KapaliAydaIkiKisiAsync();

        // Ayşe'nin haziranda başlayan ücreti var: marta yazılanı kapalı aya varmaz, Burak'ınki varır.
        (Kapanislar Kisi, string Ay)[][] yasaklar =
        [
            [(ayse, "2026-03"), (burak, "2026-03")], [(burak, "2026-03"), (ayse, "2026-03")],
            [(ayse, "2026-12"), (burak, "2026-11")], [(ayse, "2026-03"), (ayse, "2026-07")],
        ];
        foreach (var kayitlar in yasaklar)
        {
            await YazAsync(kayitlar).Should().ThrowAsync<ConflictException>().WithMessage("Kasım 2026 kapatılmış.*");
        }

        await YazAsync((ayse, "2026-03"), (burak, "2026-12")).Should().NotThrowAsync();
        ((await ayse.Hesap.UcretlerAsync()).Count, (await burak.Hesap.UcretlerAsync()).Count).Should().Be((3, 2), "reddedilenlerden hiçbiri kalmadı");

        Func<Task> YazAsync(params (Kapanislar Kisi, string Ay)[] kayitlar) => () => TopluYazAsync(ayse, db =>
        {
            db.AddRange(kayitlar.Select(kayit => new EmployeeWage
            {
                EmployeeId = kayit.Kisi.Izin.Personel, EffectiveFrom = Tarih($"{kayit.Ay}-01"), AmountProtected = "deneme", CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = "deneme",
            }));
            return Task.CompletedTask;
        });
    }

    /// <summary>Çalışanın kendi girişinden gelen istek de aynı kilitten geçer.</summary>
    [Fact]
    public async Task CalisaninKendiTalebi_KapaliAyaGirilemez()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        var ayse = new Kapanislar(new(new(new(fikstur, yetkili.Firma, yetkili.Token, calisan.Personel))));
        (await ayse.Izin.DuzenYazAsync(DuzenGunu, Hafta())).EnsureSuccessStatusCode();
        var talep = await calisan.IzinIsteAsync("2026-11-23", "2026-11-24", "unpaid");
        (await ayse.AyAsync()).Items[0].IsBlocker.Should().BeTrue("çalışanın kararsız talebi de engeller");
        (await calisan.IzinGeriAlAsync(talep.Id, talep.Version)).EnsureSuccessStatusCode();
        await ayse.KapatAsync();

        await ReddedilirAsync(calisan.IzinIsteDeneAsync("2026-11-23", "2026-11-24", "unpaid"), HttpStatusCode.Conflict, "month_closed");
        await calisan.IzinIsteAsync("2026-12-21", "2026-12-22", "unpaid");
    }

    /// <summary>Kasım 2026 iki kişiyle kapalı; Ayşe'nin haziranda bir ücreti daha var.</summary>
    private async Task<(Kapanislar Ayse, Kapanislar Burak)> KapaliAydaIkiKisiAsync()
    {
        var ayse = await HazirAsync(fikstur);
        var burak = await ayse.PersonelAsync("Burak");
        await TamamAsync(ayse.Hesap.UcretYazAsync("2026-06", 50_000m));
        await ayse.KapatAsync();
        return (ayse, burak);
    }

    /// <summary>Birçok kişiyi tek kaydetmede değiştiren işlem; ekrandaki işlemler tek kişiliktir.</summary>
    private async Task TopluYazAsync(Kapanislar firma, Func<TenantDbContext, Task> degistir)
    {
        await using var kapsam = await fikstur.Kimlik.Uygulama.Services.GetRequiredService<TenantScopeFactory>()
            .OpenAsync(firma.Izin.Firma.Id, CancellationToken.None);
        var db = kapsam.ServiceProvider.GetRequiredService<TenantDbContext>();
        await degistir(db);
        await db.SaveChangesAsync();
    }

    private static async Task<HttpResponseMessage> KartAsync(Kapanislar kisi, string giris, string? cikis, bool tarihYanlisti = false)
    {
        var kart = await kisi.Izin.KartAsync();
        return await kisi.Izin.KartiDuzeltAsync(
            kart, kart.Employee with
            {
                HireDate = Tarih(giris), TerminationDate = cikis is null ? null : Tarih(cikis),
                TerminationReason = cikis is null ? null : kart.Employee.TerminationReason,
            }, tarihYanlisti);
    }
}
