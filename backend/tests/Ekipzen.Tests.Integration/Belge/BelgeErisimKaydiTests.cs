using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Belge;

/// <summary>Özlük belgesini kimin ne zaman açtığının kaydı; gerçek erişim kapısı, disk ve SQL Server. Kişiler uydurmadır.</summary>
public sealed partial class BelgeErisimKaydiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string FirmaOneki = "api/firmalar/{firmaId:int}";
    private const string KayitYazan = "INSERT INTO [DocumentOpenings]";

    /// <summary>
    /// Kabul ölçütü: dosyanın sunucudan çıktığı her yol kaydedilir. Okuyan bütün firma uçlarını uygulamadan kendisi
    /// bulur ve yanıtında dosyanın içeriği olanı sayar; yeni yazılan bir uç kaydı atlarsa burada yakalanır. Firmanın
    /// ilk personelinin, belgesinin ve gönderisinin numarası 1'dir, her uç onlarla çağrılır.
    /// </summary>
    [Fact]
    public async Task DosyaVerenHerUc_BirSatirYazar_OtekilerYazmaz()
    {
        var (yetkili, calisan) = await KurAsync();
        (await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry")).Id.Should().Be(1);
        (await calisan.GonderAsync()).Id.Should().Be(1);
        var dosyaVerenler = new List<string>();

        foreach (var adres in OkuyanUclar())
        {
            foreach (var kisi in new Kisi[] { yetkili, calisan })
            {
                var once = await SatirSayisiAsync(yetkili);
                var yanit = await kisi.GetirAsync($"/{Parametre().Replace(adres.Replace("{firmaId:int}", $"{yetkili.Firma.Id}"), "1")}");
                var yazilan = await SatirSayisiAsync(yetkili) - once;

                var dosyaVar = DosyaTasir(await yanit.Content.ReadAsByteArrayAsync());
                yazilan.Should().Be(dosyaVar ? 1 : 0, adres);
                if (dosyaVar)
                {
                    dosyaVerenler.Add(adres[FirmaOneki.Length..]);
                }
            }
        }

        dosyaVerenler.Should().BeEquivalentTo(
            "/personel/{personelId:int}/belgeler/{belgeId:int}/dosya",
            "/personel/{personelId:int}/gelen-belgeler/{gonderiId:int}/dosya",
            "/ben/belgeler/{gonderiId:int}/dosya",
            "/ben/dosyam/{belgeId:int}/dosya");
    }

    /// <summary>Kabul ölçütü: firma yetkilisi kimin, hangi rolle, kimin hangi belgesini ne zaman açtığını görür.</summary>
    [Fact]
    public async Task Yetkili_KiminNeyiNeZamanActiginiGorur()
    {
        var (yetkili, calisan) = await KurAsync();
        var musavir = await yetkili.MusavirAsync();
        var belge = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        var gonderi = await calisan.GonderAsync("other_health");

        await AcAsync(musavir, $"personel/{calisan.Personel}/belgeler/{belge.Id}/dosya");
        await AcAsync(yetkili, $"personel/{calisan.Personel}/gelen-belgeler/{gonderi.Id}/dosya");
        await AcAsync(calisan, $"ben/dosyam/{belge.Id}/dosya");
        await AcAsync(calisan, $"ben/belgeler/{gonderi.Id}/dosya");

        var kayitlar = await KayitlarAsync(yetkili);
        kayitlar.Total.Should().Be(4);
        kayitlar.Items.Select(k => (k.Role, k.Email, k.Type, k.IsSubmission)).Should().Equal(
            (AccessRole.Employee, calisan.Eposta, "other_health", true),
            (AccessRole.Employee, calisan.Eposta, "sgk_entry", false),
            (AccessRole.CompanyAdmin, yetkili.Eposta, "other_health", true),
            (AccessRole.Advisor, musavir.Eposta, "sgk_entry", false));
        kayitlar.Items.Select(k => k.Name is null).Should().Equal(true, true, false, false);
        kayitlar.Items.Should().OnlyContain(k => k.EmployeeId == calisan.Personel && k.FirstName == "Ayşe" && k.LastName == "Yılmaz");
        kayitlar.Items.Select(k => k.OpenedAtUtc).Should().BeInDescendingOrder()
            .And.OnlyContain(an => an.Kind == DateTimeKind.Utc && an > DateTime.UtcNow.AddMinutes(-5));
        kayitlar.Items[3].AddedAtUtc.Should().BeCloseTo(belge.UploadedAtUtc, TimeSpan.FromSeconds(1));

        // Firma kabul ederken türü düzeltti: eski açılışlar da belgenin doğru türünü söyler.
        (await yetkili.KabulAsync(calisan.Personel, gonderi.Id, new DocumentDetails { Type = "health_report" })).EnsureSuccessStatusCode();
        (await KayitlarAsync(yetkili)).Items[0].Type.Should().Be("health_report");
    }

    /// <summary>Kabul ölçütü: kaydı müşavir ve çalışan göremez.</summary>
    [Fact]
    public async Task Kaydi_YalnizFirmaYetkilisiGorur()
    {
        var (yetkili, calisan) = await KurAsync();
        var musavir = await yetkili.MusavirAsync();
        var komsu = await FirmaTarafi.YetkiliAsync(fikstur);

        var ret = await musavir.GetirAsync("belge-erisimleri");
        ret.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Kisi.SorunAsync(ret)).Code.Should().Be("company_admin_required");
        (await calisan.GetirAsync("belge-erisimleri")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await (komsu with { Firma = yetkili.Firma }).GetirAsync("belge-erisimleri")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yetkili.GetirAsync("belge-erisimleri")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Kabul ölçütü: kaydı değiştiren ya da silen uç yoktur; koddaki bir hata da veritabanında durur.</summary>
    [Fact]
    public async Task Kayit_DegistirilemezVeSilinemez()
    {
        Uclar().Where(uc => uc.Adres.Contains("erisimleri", StringComparison.Ordinal) && uc.Adres.StartsWith(FirmaOneki, StringComparison.Ordinal))
            .Should().Equal(("GET", $"{FirmaOneki}/belge-erisimleri"));

        var (yetkili, calisan) = await KurAsync();
        var belge = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        await AcAsync(yetkili, $"personel/{calisan.Personel}/belgeler/{belge.Id}/dosya");

        foreach (var sql in new[]
        {
            "UPDATE DocumentOpenings SET OpenedByEmail = N'baskasi@ornek.test'",
            "DELETE FROM DocumentOpenings",
            $"DELETE FROM EmployeeDocuments WHERE Id = {belge.Id}",
        })
        {
            await FluentActions.Awaiting(() => TestSunucusu.CalistirAsync(yetkili.Firma.DatabaseName, sql))
                .Should().ThrowAsync<SqlException>(sql);
        }

        (await KayitlarAsync(yetkili)).Items.Should().ContainSingle().Which.Email.Should().Be(yetkili.Eposta);
    }

    /// <summary>Kayıt yazılamıyorsa belge verilmez: izsiz açılış olmaz.</summary>
    [Fact]
    public async Task KayitYazilamazsa_BelgeVerilmez()
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(new KomutuDegistiren(KayitYazan, "SELECT 1/0"))));
        var (yetkili, calisan) = await KurAsync();
        var belge = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        var gonderi = await calisan.GonderAsync();

        foreach (var (kisi, yol) in new (Kisi, string)[]
        {
            (yetkili, $"personel/{calisan.Personel}/belgeler/{belge.Id}/dosya"),
            (calisan, $"ben/belgeler/{gonderi.Id}/dosya"),
        })
        {
            var yanit = await (kisi with { Uygulama = uygulama }).GetirAsync(yol);

            yanit.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            DosyaTasir(await yanit.Content.ReadAsByteArrayAsync()).Should().BeFalse();
        }

        (await SatirSayisiAsync(yetkili)).Should().Be(0);
    }

    /// <summary>Kimseye verilmeyen dosya açılmış görünmez.</summary>
    [Fact]
    public async Task AcilamayanBelge_KaydaGecmez()
    {
        var (yetkili, calisan) = await KurAsync();
        var baskasi = await yetkili.PersonelEkleAsync("Can");
        var geriCekilen = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        (await yetkili.PostaAsync($"personel/{calisan.Personel}/belgeler/{geriCekilen.Id}/geri-cek", new { reason = "yanlış" }))
            .EnsureSuccessStatusCode();
        var kapali = await yetkili.ArsiveEkleAsync(calisan.Personel, "wage_attachment");
        var kayip = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        Array.ForEach(Directory.GetFiles(Path.Combine(fikstur.Kimlik.BelgeKlasoru, $"{yetkili.Firma.Id}")), File.Delete);

        HttpResponseMessage[] denemeler =
        [
            await yetkili.GetirAsync($"personel/{calisan.Personel}/belgeler/{geriCekilen.Id}/dosya"),
            await yetkili.GetirAsync($"personel/{baskasi}/belgeler/{kapali.Id}/dosya"),
            await yetkili.GetirAsync($"personel/{calisan.Personel}/belgeler/{kayip.Id}/dosya"),
            await calisan.GetirAsync($"ben/dosyam/{kapali.Id}/dosya"),
        ];

        denemeler.Select(d => d.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.NotFound);
        (await SatirSayisiAsync(yetkili)).Should().Be(0);
    }

    /// <summary>Kabul ölçütü: kişinin erişimi kapansa, hesabının adı ve adresi değişse de kaydın söylediği kişi değişmez.</summary>
    [Fact]
    public async Task ErisimiKapananVeHesabiDegisen_KayittaAyniKisidir()
    {
        var (yetkili, calisan) = await KurAsync();
        var musavir = await yetkili.MusavirAsync();
        var belge = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        await AcAsync(musavir, $"personel/{calisan.Personel}/belgeler/{belge.Id}/dosya");
        await AcAsync(calisan, $"ben/dosyam/{belge.Id}/dosya");
        var once = (await KayitlarAsync(yetkili)).Items;

        (await fikstur.KapatAsync(yetkili.Firma.Id, musavir.Eposta)).EnsureSuccessStatusCode();
        (await yetkili.GirisiKapatAsync(calisan.Personel)).EnsureSuccessStatusCode();
        await TestSunucusu.CalistirAsync(fikstur.Kimlik.Veritabani.Ad, $"""
            UPDATE AspNetUsers SET DisplayName = N'Yeni Ad', Email = CONCAT(N'yeni-', Email), NormalizedEmail = CONCAT(N'YENI-', NormalizedEmail)
            WHERE Email IN (N'{musavir.Eposta}', N'{calisan.Eposta}')
            """);

        (await KayitlarAsync(yetkili)).Items.Should().BeEquivalentTo(once, o => o.WithStrictOrdering());
        once[1].Name.Should().NotBeNullOrEmpty().And.NotBe("Yeni Ad");
    }

    /// <summary>Hesabı önce başka bir firma açtıysa adını o firma yazmıştır; kayıt bunu bu firmaya söylemez.</summary>
    [Fact]
    public async Task CalisaninHesabindakiAd_BaskaFirmadanSizmaz()
    {
        var onceki = await FirmaTarafi.YetkiliAsync(fikstur);
        var hesap = await onceki.CalisanAsync(await onceki.PersonelEkleAsync("Öncekindeki"));
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync(eposta: hesap.Eposta, token: hesap.Token);
        await calisan.GonderAsync();

        await AcAsync(calisan, "ben/belgeler/1/dosya");

        (await (await yetkili.GetirAsync("belge-erisimleri")).Content.ReadAsStringAsync())
            .Should().Contain(calisan.Eposta).And.NotContain("ncekindeki");
        (await TestSunucusu.OkuAsync<string>(yetkili.Firma.DatabaseName, "SELECT (SELECT * FROM DocumentOpenings FOR XML PATH)"))
            .Should().NotContain("ncekindeki");
    }

    /// <summary>
    /// Yetkilinin ve müşavirin kayıttaki adı operatörün bu firma için yazdığıdır; hesap önceden başka bir adla açılmış
    /// olsa da. Fikstürün erişim isteği "Mehmet Kaya", kurulum isteği "Ayşe Yılmaz" yazar.
    /// </summary>
    [Fact]
    public async Task YetkiliVeMusavirinAdi_OperatorunYazdigidir()
    {
        var onceki = await FirmaTarafi.YetkiliAsync(fikstur);
        var musavirHesabi = await onceki.CalisanAsync(await onceki.PersonelEkleAsync("Öncekindeki"));
        var yetkiliHesabi = await onceki.CalisanAsync(await onceki.PersonelEkleAsync("Öncekindeki"));
        var firma = await fikstur.KuruluFirmaAsync(eposta: yetkiliHesabi.Eposta);
        await fikstur.MusavirYapAsync(firma.Id, musavirHesabi.Eposta);
        var yetkili = new FirmaTarafi(fikstur, firma, yetkiliHesabi.Eposta, yetkiliHesabi.Token);
        var musavir = yetkili with { Eposta = musavirHesabi.Eposta, Token = musavirHesabi.Token };
        var sonraki = await FirmaTarafi.YetkiliAsync(fikstur);
        await sonraki.CalisanAsync(await sonraki.PersonelEkleAsync("Sonrakindeki"), musavir.Eposta, musavir.Token);
        var personel = await yetkili.PersonelEkleAsync();
        var belge = await yetkili.ArsiveEkleAsync(personel, "sgk_entry");

        await AcAsync(yetkili, $"personel/{personel}/belgeler/{belge.Id}/dosya");
        await AcAsync(musavir, $"personel/{personel}/belgeler/{belge.Id}/dosya");

        (await KayitlarAsync(yetkili)).Items.Select(k => k.Name).Should().Equal("Mehmet Kaya", "Ayşe Yılmaz");
    }

    [Fact]
    public async Task Liste_SayfalanirVePersoneleGoreSuzulur()
    {
        var (yetkili, calisan) = await KurAsync();
        var can = await yetkili.PersonelEkleAsync("Can");
        var ayseninki = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        var caninki = await yetkili.ArsiveEkleAsync(can, "identity_card");
        for (var i = 0; i < 3; i++)
        {
            await AcAsync(yetkili, $"personel/{calisan.Personel}/belgeler/{ayseninki.Id}/dosya");
        }

        await AcAsync(yetkili, $"personel/{can}/belgeler/{caninki.Id}/dosya");

        var ilk = await KayitlarAsync(yetkili, "?pageSize=3");
        var ikinci = await KayitlarAsync(yetkili, "?pageSize=3&page=2");
        (ilk.Total, ilk.Items.Count, ikinci.Items.Count).Should().Be((4, 3, 1), "art arda açılış da ayrı satırdır");
        ilk.Items.Concat(ikinci.Items).Select(k => k.Id).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
        ilk.Items[0].FirstName.Should().Be("Can");

        var suzulen = await KayitlarAsync(yetkili, $"?employeeId={calisan.Personel}&pageSize=2");
        (suzulen.Total, suzulen.Items.Count).Should().Be((3, 2));
        suzulen.Items.Should().OnlyContain(k => k.EmployeeId == calisan.Personel);

        foreach (var gecersiz in new[] { "?page=0", "?pageSize=0", "?pageSize=101" })
        {
            (await yetkili.GetirAsync($"belge-erisimleri{gecersiz}")).StatusCode.Should().Be(HttpStatusCode.BadRequest, gecersiz);
        }
    }

    /// <summary>
    /// Açan, kabul eden, geri çeken ve kartı düzelten istekler aynı anda: hiçbiri kilitlenmez, verilen her dosyanın tam
    /// bir satırı olur.
    /// </summary>
    [Fact]
    public async Task AyniAndaGelenIsteklerde_VerilenDosyaKadarSatirOlur()
    {
        var (yetkili, calisan) = await KurAsync();
        var kalan = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        var cekilecek = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        var gonderi = await calisan.GonderAsync();
        var acanlar = Enumerable.Range(0, 24).Select(i => (i % 4) switch
        {
            0 => yetkili.GetirAsync($"personel/{calisan.Personel}/belgeler/{kalan.Id}/dosya"),
            1 => yetkili.GetirAsync($"personel/{calisan.Personel}/belgeler/{cekilecek.Id}/dosya"),
            2 => yetkili.GetirAsync($"personel/{calisan.Personel}/gelen-belgeler/{gonderi.Id}/dosya"),
            _ => calisan.GetirAsync($"ben/belgeler/{gonderi.Id}/dosya"),
        }).ToList();
        var yazanlar = new[]
        {
            yetkili.KabulAsync(calisan.Personel, gonderi.Id, new DocumentDetails { Type = "health_report" }),
            yetkili.PostaAsync($"personel/{calisan.Personel}/belgeler/{cekilecek.Id}/geri-cek", new { reason = "yanlış" }),
        };
        var cikis = yetkili.CikisYazAsync(calisan.Personel, DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)));

        (await Task.WhenAll(yazanlar)).Should().OnlyContain(y => y.StatusCode == HttpStatusCode.OK);
        await cikis;
        var acilan = await Task.WhenAll(acanlar);

        acilan.Should().OnlyContain(y => y.StatusCode == HttpStatusCode.OK || y.StatusCode == HttpStatusCode.NotFound);
        (await SatirSayisiAsync(yetkili)).Should().Be(acilan.Count(y => y.IsSuccessStatusCode));
    }

    /// <summary>Açanın adı ve adresi ile belgenin adı en ayrıntılı günlükte de, belgenin adı kayıtta da geçmez.</summary>
    [Fact]
    public async Task KisiselMetinler_GunlugeDusmez_BelgeAdiKayittaYoktur()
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
        var (yetkili, calisan) = await KurAsync();
        var musavir = await yetkili.MusavirAsync();
        var belge = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");

        await AcAsync(musavir with { Uygulama = uygulama }, $"personel/{calisan.Personel}/belgeler/{belge.Id}/dosya");
        await AcAsync(calisan with { Uygulama = uygulama }, $"ben/dosyam/{belge.Id}/dosya");
        var ad = (await KayitlarAsync(yetkili with { Uygulama = uygulama })).Items[1].Name!;

        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception).ToList();
        yazilanlar.Should().Contain(y => y.Contains(KayitYazan), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => y.Contains(ad) || y.Contains(musavir.Eposta) || y.Contains(calisan.Eposta) || y.Contains("raporu"))
            .Should().BeEmpty();
        (await TestSunucusu.OkuAsync<string>(yetkili.Firma.DatabaseName, "SELECT (SELECT * FROM DocumentOpenings FOR XML PATH)"))
            .Should().NotContain("raporu").And.NotContain("11111111110");
    }

    private async Task<(FirmaTarafi Yetkili, CalisanKisi Calisan)> KurAsync()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        return (yetkili, await yetkili.CalisanAsync());
    }

    private static async Task AcAsync(Kisi kisi, string yol)
    {
        var yanit = await kisi.GetirAsync(yol);
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, yol);
        (await yanit.Content.ReadAsByteArrayAsync()).Should().Equal(Kisi.Pdf);
    }

    private static Task<PagedResult<DocumentOpeningDto>> KayitlarAsync(FirmaTarafi yetkili, string sorgu = "") =>
        yetkili.OkuAsync<PagedResult<DocumentOpeningDto>>($"belge-erisimleri{sorgu}");

    private static Task<int> SatirSayisiAsync(FirmaTarafi yetkili) =>
        TestSunucusu.OkuAsync<int>(yetkili.Firma.DatabaseName, "SELECT COUNT(*) FROM DocumentOpenings");

    /// <summary>Dosya olduğu gibi ya da JSON içinde Base64 olarak gelebilir.</summary>
    private static bool DosyaTasir(byte[] yanit) =>
        yanit.AsSpan().IndexOf(Kisi.Pdf) >= 0
        || Encoding.UTF8.GetString(yanit).Contains(Convert.ToBase64String(Kisi.Pdf), StringComparison.Ordinal);

    private IEnumerable<string> OkuyanUclar() => Uclar()
        .Where(uc => uc.Yontem == "GET" && uc.Adres.StartsWith(FirmaOneki, StringComparison.Ordinal))
        .Select(uc => uc.Adres);

    private IEnumerable<(string Yontem, string Adres)> Uclar() =>
        fikstur.Kimlik.Uygulama.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(uc => (
                uc.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0] ?? "GET",
                uc.RoutePattern.RawText!.TrimStart('/')));

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parametre();
}
