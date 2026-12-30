using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Ekipzen.Application.Features.Access;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Firma;

public sealed partial class ErisimKapisiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string FirmaOneki = "api/firmalar/{firmaId:int}";

    [Fact]
    public async Task Musavir_AveByeGirer_Cde404Alir()
    {
        var a = await fikstur.KuruluFirmaAsync("A Ltd.");
        var b = await fikstur.KuruluFirmaAsync("B Ltd.");
        var c = await fikstur.KuruluFirmaAsync("C Ltd.");
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(a.Id, eposta);
        await fikstur.MusavirYapAsync(b.Id, eposta);

        (await FirmaAsync(a.Id, token)).Should().Be(new CompanyDto(a.Id, "A Ltd.", AccessRole.Advisor));
        (await FirmaAsync(b.Id, token)).Should().Be(new CompanyDto(b.Id, "B Ltd.", AccessRole.Advisor));

        var yetkisiz = await GetirAsync(c.Id, token);
        var olmayan = await GetirAsync(int.MaxValue, token);
        yetkisiz.StatusCode.Should().Be(HttpStatusCode.NotFound);
        olmayan.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SorunAsync(yetkisiz)).Should().Be(await SorunAsync(olmayan), "yanıt, firmanın var olduğunu söylememeli");
    }

    [Fact]
    public async Task ErisimiKapatilinca_AyniOturumunSonrakiIstegiReddedilir()
    {
        var a = await fikstur.KuruluFirmaAsync();
        var b = await fikstur.KuruluFirmaAsync();
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(a.Id, eposta);
        await fikstur.MusavirYapAsync(b.Id, eposta);
        (await GetirAsync(a.Id, token)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await fikstur.KapatAsync(a.Id, eposta)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await GetirAsync(a.Id, token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetirAsync(b.Id, token)).StatusCode.Should().Be(HttpStatusCode.OK, "öteki firmadaki erişim sürer");
    }

    [Fact]
    public async Task AyniKisi_BirFirmadaYetkili_OtekindeMusavirOlabilir()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var ofis = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var musteri = await fikstur.KuruluFirmaAsync();
        await fikstur.MusavirYapAsync(musteri.Id, eposta);

        (await FirmaAsync(ofis.Id, token)).Role.Should().Be(AccessRole.CompanyAdmin);
        (await FirmaAsync(musteri.Id, token)).Role.Should().Be(AccessRole.Advisor);
    }

    /// <summary>İki sekmede iki firma: aynı oturumla aynı anda gelen istekler birbirine karışmaz.</summary>
    [Fact]
    public async Task AyniAndaIkiFirma_HerAdresKendiVerisiniOkurVeYazar()
    {
        var a = await fikstur.TabloluFirmaAsync();
        var b = await fikstur.TabloluFirmaAsync();
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(a.Id, eposta);
        await fikstur.MusavirYapAsync(b.Id, eposta);
        await using var uygulama = fikstur.DenemeUygulamasi();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(async i =>
        {
            var (firma, ad) = i % 2 == 0 ? (a.Id, "A'nın kaydı") : (b.Id, "B'nin kaydı");
            var yanit = await fikstur.Kimlik.GonderAsync($"/api/firmalar/{firma}/deneme", ad, token, uygulama);
            yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        }));

        (await KayitlarAsync(a.Id, token, uygulama)).Should().HaveCount(10).And.AllBe("A'nın kaydı");
        (await KayitlarAsync(b.Id, token, uygulama)).Should().HaveCount(10).And.AllBe("B'nin kaydı");
        (await TestSunucusu.OkuAsync<int>(a.DatabaseName, "SELECT COUNT(*) FROM DenemeKaydi WHERE Ad LIKE N'A%'"))
            .Should().Be(10);
    }

    /// <summary>
    /// Uygulamadaki bütün firma uçlarını kendisi bulur; ileride eklenen uç da denenir. Herkese açık
    /// işaretlenmiş deneme ucu da aralarındadır.
    /// </summary>
    [Fact]
    public async Task ButunFirmaUclari_ErisimiOlmayanaKapalidir()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var (_, token) = await GirisYapmisKisiAsync();
        await using var uygulama = fikstur.DenemeUygulamasi();
        var uclar = Uclar(uygulama).Where(uc => uc.Adres.StartsWith(FirmaOneki, StringComparison.Ordinal)).ToList();
        uclar.Should().HaveCountGreaterThanOrEqualTo(4);

        foreach (var (yontem, adres) in uclar)
        {
            var yol = Parametre().Replace(adres.Replace("{firmaId:int}", $"{firma.Id}"), "1");

            (await IsteAsync(uygulama, yontem, yol, null)).StatusCode
                .Should().Be(HttpStatusCode.Unauthorized, $"{yontem} {adres} oturum istemeli");
            var yanit = await IsteAsync(uygulama, yontem, yol, token);
            yanit.StatusCode.Should().Be(HttpStatusCode.NotFound, $"{yontem} {adres} erişim istemeli");
            (await SorunAsync(yanit)).Title.Should().Be("Firma bulunamadı.");
        }
    }

    /// <summary>Kabul ölçütü: kodu kurmamış hesap hiçbir firma verisine ulaşamaz. Kişinin erişimi açıktır, engel yalnız budur.</summary>
    [Fact]
    public async Task KoduKurmamisHesap_ErisimiOlsaDa_HicbirFirmaUcunaUlasamaz()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.TabloluFirmaAsync(eposta);
        var token = (await fikstur.Kimlik.GirisAsync(eposta)).AccessToken;
        await using var uygulama = fikstur.DenemeUygulamasi();
        var uclar = Uclar(uygulama).Where(uc => uc.Adres.StartsWith(FirmaOneki, StringComparison.Ordinal)).ToList();
        uclar.Should().HaveCountGreaterThanOrEqualTo(4);

        foreach (var (yontem, adres) in uclar)
        {
            var yanit = await IsteAsync(
                uygulama, yontem, Parametre().Replace(adres.Replace("{firmaId:int}", $"{firma.Id}"), "1"), token);

            yanit.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{yontem} {adres} iki adımlı giriş istemeli");
            (await SorunAsync(yanit)).Code.Should().Be("two_factor_setup_required");
        }

        (await GetirAsync(int.MaxValue, token)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden, "yanıt, firmanın var olup olmadığını söylememeli");
        (await GetirAsync(firma.Id, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.OK, "kurulum yapılınca aynı kişi girer");
    }

    /// <summary>Kurulumdan önce yalnız parolayla açılmış oturum, kurulumdan sonra da firmaya giremez.</summary>
    [Fact]
    public async Task KodsuzAcilmisOturumunTokeni_KurulumdanSonraDaFirmayaGiremez()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var kodsuz = await fikstur.Kimlik.GirisAsync(eposta);

        await fikstur.Kimlik.IkiAdimKurAsync(eposta);

        (await GetirAsync(firma.Id, kodsuz.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Kapı oturuma ve iki adımlı girişe ayrı okumalarla bakar; kurulum hangisinden önce biterse bitsin sonuç aynıdır.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task KurulumKapininOkumalariSirasindaBiterse_KodsuzOturumFirmayaGiremez(int bekleyenOkuma)
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var kodsuz = await fikstur.Kimlik.GirisAsync(eposta);
        var durak = new Durak();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<PlatformDbContext>(o =>
            o.AddInterceptors(new SiradakiOkumayiBekleten(durak, bekleyenOkuma))));

        var istek = Task.Run(() => fikstur.Kimlik.GetirAsync($"/api/firmalar/{firma.Id}", kodsuz.AccessToken, uygulama));
        await durak.VarildiAsync();
        await fikstur.Kimlik.IkiAdimKurAsync(eposta);
        durak.Birak();

        (await istek).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OperatorSifirlayinca_AcikOturumunSonrakiIstegiReddedilir_YenidenKurulumEskisiniAcmaz()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var eski = await fikstur.Kimlik.IkiAdimliGirisAsync(eposta);
        (await GetirAsync(firma.Id, eski.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await fikstur.Kimlik.IkiAdimSifirlaAsync(eposta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetirAsync(firma.Id, eski.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var yeni = await fikstur.Kimlik.IkiAdimliGirisAsync(eposta);
        (await GetirAsync(firma.Id, eski.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GetirAsync(firma.Id, yeni.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CikisYapilinca_EldekiTokenFirmayaGiremez_YenilenenOturumGirer()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var oturum = await fikstur.Kimlik.IkiAdimliGirisAsync(eposta);
        var yenilenen = await KimlikFiksturu.OkuAsync(await fikstur.Kimlik.YenileAsync(oturum.RefreshToken));
        (await GetirAsync(firma.Id, oturum.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetirAsync(firma.Id, yenilenen.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        await fikstur.Kimlik.GonderAsync("/api/auth/logout", new { refreshToken = yenilenen.RefreshToken });

        (await GetirAsync(firma.Id, yenilenen.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Firma verisi dönen her ucun adresinde firma numarası bulunur. Test veriyi dönüp dönmediğini
    /// bilemez, bu yüzden tersinden sorar: numara taşımayan uçlar yalnız bunlardır. Listeye ekleme
    /// yapmadan önce ucun firma verisine dokunmadığından emin olun.
    /// </summary>
    [Fact]
    public void AdresindeFirmaNumarasiOlmayanUclar_YalnizBunlardir() =>
        Uclar(fikstur.Kimlik.Uygulama)
            .Select(uc => uc.Adres)
            .Where(adres => adres != FirmaOneki && !adres.StartsWith(FirmaOneki + "/", StringComparison.Ordinal))
            .Should().BeEquivalentTo(
                "api/auth/login",
                "api/auth/refresh",
                "api/auth/logout",
                "api/auth/accept-invite",
                "api/auth/change-password",
                "api/auth/forgot-password",
                "api/auth/reset-password",
                "api/auth/two-factor/setup",
                "api/auth/two-factor/enable",
                "api/me",

                // Kişinin firmalarını erişim kayıtlarından bulur ve her birine kapıdan girer (FirmaListesiTests).
                "api/firmalar",

                // Aynı yoldan okurlar (EksikBelgeTests, SureBildirimiTests, MusavirPaneliTests, HatirlatmaSecimiTests).
                "api/eksik-belgeler",
                "api/musavir-paneli",
                "api/firmalar/belge-sureleri",
                "api/hatirlatmalar",

                // Yalnız kişinin kendi seçimini platforma yazar.
                "api/hatirlatmalar/secim",
                "api/operator/hatirlatmalar",
                "api/operator/firmalar",
                "api/operator/firmalar/tablolar/guncelle",
                "api/operator/firmalar/{firmaId:int}/erisimler",
                "api/operator/firmalar/{firmaId:int}/erisimler/kapat",
                "api/operator/kisiler/iki-adimli-giris/sifirla",
                "health");

    /// <summary>Yukarıdaki test atlansa bile numarasız uç veri dönemez.</summary>
    [Fact]
    public async Task NumarasizUc_FirmaVeritabaninaUlasamaz()
    {
        var (_, token) = await GirisYapmisKisiAsync();
        var gunluk = new Gunluk();
        await using var deneme = fikstur.DenemeUygulamasi(s => s.AddSingleton<ILogEventSink>(gunluk));

        (await fikstur.Kimlik.GetirAsync("/api/deneme-numarasiz", token, deneme))
            .StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        gunluk.Olaylar.Should().Contain(o => o.Exception != null && o.Exception.Message.Contains("Firma seçilmeden"));
    }

    [Theory]
    [InlineData(TenantStatus.Provisioning)]
    [InlineData(TenantStatus.Frozen)]
    public async Task AcikOlmayanFirma_ErisimiOlana503_Olmayana404Doner(TenantStatus durum)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        await fikstur.DurumYazAsync(firma.Id, durum);

        (await GetirAsync(firma.Id, token)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await GetirAsync(firma.Id, (await GirisYapmisKisiAsync()).Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task KapaliVeritabani_503Doner_NedeniYalnizGunlukteDurur()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<ILogEventSink>(gunluk));
        await TestSunucusu.CalistirAsync(
            "master", $"ALTER DATABASE [{firma.DatabaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE");
        try
        {
            var yanit = await fikstur.Kimlik.GetirAsync($"/api/firmalar/{firma.Id}", token, uygulama);

            yanit.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await yanit.Content.ReadAsStringAsync()).Should()
                .Contain("Biraz sonra yeniden deneyin").And.NotContain(firma.DatabaseName);
            gunluk.Olaylar.Should().ContainSingle(o => o.Level == LogEventLevel.Error && o.Exception != null)
                .Which.Exception!.GetBaseException().Should().BeOfType<SqlException>();
        }
        finally
        {
            await TestSunucusu.CalistirAsync("master", $"ALTER DATABASE [{firma.DatabaseName}] SET ONLINE");
        }
    }

    /// <summary>Kapı firmayı açık bulduktan sonra veritabanı kapanırsa da yanıt, baştan kapalı firmanınkidir.</summary>
    [Theory]
    [InlineData("GET", "FROM [DenemeKaydi]")]
    [InlineData("POST", "INSERT INTO [DenemeKaydi]")]
    public async Task VeritabaniIstekSurerkenKapanirsa_503Doner(string yontem, string komut)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.TabloluFirmaAsync(eposta);
        var adres = $"/api/firmalar/{firma.Id}/deneme";
        var gunluk = new Gunluk();
        var durak = new Durak();
        await using var uygulama = fikstur.DenemeUygulamasi(s =>
        {
            s.AddSingleton<ILogEventSink>(gunluk);
            s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(new KomutuBekleten(durak, komut)));
        });

        var istek = Task.Run(() => yontem == "GET"
            ? fikstur.Kimlik.GetirAsync(adres, token, uygulama)
            : fikstur.Kimlik.GonderAsync(adres, "kayıt", token, uygulama));
        await durak.VarildiAsync();
        await TestSunucusu.CalistirAsync(
            "master", $"ALTER DATABASE [{firma.DatabaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE");
        try
        {
            durak.Birak();
            var yanit = await istek;

            yanit.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await yanit.Content.ReadAsStringAsync()).Should()
                .Contain("Biraz sonra yeniden deneyin").And.NotContain(firma.DatabaseName);
            gunluk.Olaylar.Should().ContainSingle(o =>
                o.Level == LogEventLevel.Error && o.Exception != null && o.Exception.Message.Contains("istek sürerken"));
        }
        finally
        {
            await TestSunucusu.CalistirAsync("master", $"ALTER DATABASE [{firma.DatabaseName}] SET ONLINE");
        }
    }

    /// <summary>
    /// 20 ve üstü ağırlıktaki hatada SQL Server bağlantıyı kendisi keser. Daha hafifi koddaki bir hatadır;
    /// "biraz sonra yeniden deneyin" demek onu gizlerdi.
    /// </summary>
    [Theory]
    [InlineData("RAISERROR(N'Bağlantı kesildi.', 20, 1) WITH LOG", HttpStatusCode.ServiceUnavailable)]
    [InlineData("SELECT Ad FROM OlmayanTablo", HttpStatusCode.InternalServerError)]
    public async Task SorguHataVerirse_YalnizKopanBaglanti503Doner(string sorgu, HttpStatusCode beklenen)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.TabloluFirmaAsync(eposta);
        await using var uygulama = fikstur.DenemeUygulamasi(s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuDegistiren("FROM [DenemeKaydi]", sorgu))));

        (await fikstur.Kimlik.GetirAsync($"/api/firmalar/{firma.Id}/deneme", token, uygulama))
            .StatusCode.Should().Be(beklenen);
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parametre();

    private static IEnumerable<(string Yontem, string Adres)> Uclar(WebApplicationFactory<Program> uygulama) =>
        uygulama.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(uc => (
                uc.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0] ?? "GET",
                uc.RoutePattern.RawText!.TrimStart('/')));

    private static async Task<HttpResponseMessage> IsteAsync(
        WebApplicationFactory<Program> uygulama, string yontem, string yol, string? token)
    {
        using var istemci = uygulama.CreateClient();
        using var istek = new HttpRequestMessage(new HttpMethod(yontem), yol);
        if (token is not null)
        {
            istek.Headers.Authorization = new("Bearer", token);
        }

        return await istemci.SendAsync(istek);
    }

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private Task<HttpResponseMessage> GetirAsync(int firma, string token) =>
        fikstur.Kimlik.GetirAsync($"/api/firmalar/{firma}", token);

    private async Task<CompanyDto> FirmaAsync(int firma, string token)
    {
        var yanit = await GetirAsync(firma, token);
        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await yanit.Content.ReadFromJsonAsync<CompanyDto>(FirmaFiksturu.Json))!;
    }

    private async Task<List<string>> KayitlarAsync(int firma, string token, WebApplicationFactory<Program> uygulama) =>
        (await (await fikstur.Kimlik.GetirAsync($"/api/firmalar/{firma}/deneme", token, uygulama))
            .Content.ReadFromJsonAsync<List<string>>())!;

    private static async Task<Sorun> SorunAsync(HttpResponseMessage yanit) =>
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!;

    private sealed record Sorun(string? Type, string? Title, int? Status, string? Detail, string? Code);
}
