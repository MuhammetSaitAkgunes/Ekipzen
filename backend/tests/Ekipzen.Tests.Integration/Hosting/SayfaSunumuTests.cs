using System.Net;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ekipzen.Tests.Integration.Hosting;

/// <summary>Arayüzün API ile aynı adresten sunulması; derlenmiş arayüzün yerini sahte dosyalar tutar.</summary>
public sealed class SayfaSunumuTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>, IDisposable
{
    private const string Kabuk = "<!doctype html><title>Ekipzen kabuk</title>";

    private readonly string _kok = Directory.CreateTempSubdirectory("ekipzen-sayfa-").FullName;

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/giris")]
    [InlineData("/app/f/12")]
    [InlineData("/apiler")]
    public async Task SayfaAdresleri_OturumsuzAcilir_VeSaklanmadanSorulur(string adres)
    {
        await using var uygulama = Uygulama();
        using var istemci = uygulama.CreateClient();

        var yanit = await istemci.GetAsync(adres);

        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        yanit.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        yanit.Headers.CacheControl!.NoCache.Should().BeTrue();
        (await yanit.Content.ReadAsStringAsync()).Should().Be(Kabuk);
    }

    [Theory]
    [InlineData("/api/olmayan")]
    [InlineData("/API/olmayan")]
    [InlineData("/api")]
    [InlineData("/api/firmalar/abc")]
    [InlineData("/health/olmayan")]
    [InlineData("/assets/olmayan.js")]
    public async Task ApiSaglikVeEksikDosya_SayfayaDusmez(string adres)
    {
        await using var uygulama = Uygulama();
        using var istemci = uygulama.CreateClient();

        var yanit = await istemci.GetAsync(adres);

        yanit.IsSuccessStatusCode.Should().BeFalse();
        (await yanit.Content.ReadAsStringAsync()).Should().NotContain("kabuk");
    }

    [Fact]
    public async Task ApiVeSaglikUclari_SayfalarVarkenDeCalisir()
    {
        await using var uygulama = Uygulama();
        using var istemci = uygulama.CreateClient();

        (await istemci.GetStringAsync("/health")).Should().Be("Healthy");
        (await istemci.GetAsync("/api/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SayfaAdresineGonderi_SayfaDonmez()
    {
        await using var uygulama = Uygulama();
        using var istemci = uygulama.CreateClient();

        var yanit = await istemci.PostAsync("/giris", new StringContent(string.Empty));

        yanit.IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task AdiIcerigineBagliDosya_SuresizSaklanir()
    {
        await using var uygulama = Uygulama();
        using var istemci = uygulama.CreateClient();

        var yanit = await istemci.GetAsync("/assets/index-abc123.js");

        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        yanit.Headers.CacheControl!.ToString().Should().Contain("immutable");
    }

    [Theory]
    [InlineData("/giris")]
    [InlineData("/assets/index-abc123.js")]
    [InlineData("/api/me")]
    public async Task HerYanit_GuvenlikBasliklariniTasir(string adres)
    {
        await using var uygulama = Uygulama();
        using var istemci = uygulama.CreateClient();

        var basliklar = (await istemci.GetAsync(adres)).Headers;

        basliklar.GetValues("Content-Security-Policy").Single()
            .Should().Contain("default-src 'none'").And.Contain("script-src 'self';").And.Contain("frame-ancestors 'none'")
            .And.NotContain("unsafe").And.NotContain("http");
        basliklar.GetValues("Referrer-Policy").Should().Equal("no-referrer");
        basliklar.GetValues("X-Frame-Options").Should().Equal("DENY");
        basliklar.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
    }

    [Fact]
    public async Task HataYaniti_GuvenlikBasliklariniTasir_VeSaklanmaz()
    {
        await using var uygulama = Uygulama();

        var yanit = await fikstur.GirisDeneAsync(KimlikFiksturu.YeniEposta(), KimlikFiksturu.Parola, uygulama);

        yanit.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        yanit.Headers.Contains("Content-Security-Policy").Should().BeTrue();
        yanit.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        yanit.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    public void Dispose() => Directory.Delete(_kok, recursive: true);

    private WebApplicationFactory<Program> Uygulama()
    {
        Directory.CreateDirectory(Path.Combine(_kok, "assets"));
        File.WriteAllText(Path.Combine(_kok, "index.html"), Kabuk);
        File.WriteAllText(Path.Combine(_kok, "assets", "index-abc123.js"), "export {};");
        return fikstur.Uygulama.WithWebHostBuilder(host => host.UseWebRoot(_kok));
    }
}
