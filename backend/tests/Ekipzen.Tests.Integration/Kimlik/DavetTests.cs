using System.Net;
using System.Net.Http.Json;
using Ekipzen.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ekipzen.Tests.Integration.Kimlik;

public sealed class DavetTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    [Fact]
    public async Task UygulamaYenidenBaslayinca_EskiDavetBaglantisiCalisir()
    {
        var eposta = KimlikFiksturu.YeniEposta();
        await using (var eski = fikstur.YeniUygulama())
        {
            await fikstur.DavetEtAsync(eposta, eski);
        }

        await using var yeni = fikstur.YeniUygulama();
        using var istemci = yeni.CreateClient();

        (await KabulEtAsync(istemci, eposta, fikstur.DavetTokeni(eposta))).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>Yukarıdaki testin gerçekten kalıcı klasörü denediğini gösterir.</summary>
    [Fact]
    public async Task AnahtarKlasoruKaybolursa_EskiDavetBaglantisiGecersizdir()
    {
        var eposta = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(eposta);
        var bosKlasor = Directory.CreateTempSubdirectory("ekipzen-bos-anahtar-").FullName;

        await using (var yeni = fikstur.YeniUygulama(ayarlar => ayarlar["DataProtection:KeysPath"] = bosKlasor))
        {
            using var istemci = yeni.CreateClient();
            (await KabulEtAsync(istemci, eposta, fikstur.DavetTokeni(eposta))).StatusCode
                .Should().Be(HttpStatusCode.BadRequest);
        }

        Directory.Delete(bosKlasor, recursive: true);
    }

    [Fact]
    public async Task DavetBaglantisi_IkinciKezCalismaz()
    {
        var eposta = await fikstur.KisiAsync();

        (await KabulEtAsync(eposta, fikstur.DavetTokeni(eposta), "Baska-Parola-3")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task BaskasininDaveti_KullanilamazVeAyniMesajiAlir()
    {
        var davetli = KimlikFiksturu.YeniEposta();
        var oteki = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(davetli);
        await fikstur.DavetEtAsync(oteki);

        var baskasi = await KabulEtAsync(oteki, fikstur.DavetTokeni(davetli));
        var olmayan = await KabulEtAsync(KimlikFiksturu.YeniEposta(), fikstur.DavetTokeni(davetli));

        baskasi.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HataAsync(baskasi, "Token")).Should().Be(await HataAsync(olmayan, "Token"));
    }

    [Fact]
    public async Task SuresiDolanDavet_KabulEdilmez()
    {
        var eposta = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(eposta);
        await using var uygulama = fikstur.YeniUygulama(servisler: servisler =>
            servisler.PostConfigure<InvitationTokenOptions>(o => o.TokenLifespan = TimeSpan.FromSeconds(-1)));
        using var istemci = uygulama.CreateClient();

        (await KabulEtAsync(istemci, eposta, fikstur.DavetTokeni(eposta))).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public void Davet_YediGunGecerlidir() =>
        fikstur.Uygulama.Services.GetRequiredService<IOptions<InvitationTokenOptions>>().Value.TokenLifespan
            .Should().Be(TimeSpan.FromDays(7), "e-posta metni yedi gün diyor");

    [Theory]
    [InlineData("Kisa-1", "Parola en az 12 karakter olmalı.")]
    [InlineData("buyukharfsiz-parola-1", "Parolada en az bir büyük harf (A-Z) olmalı.")]
    [InlineData("Rakamsiz-Parola", "Parolada en az bir rakam olmalı.")]
    public async Task ZayifParola_TurkceMesajlaReddedilir_VeDavetGecerliKalir(string parola, string mesaj)
    {
        var eposta = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(eposta);

        var yanit = await KabulEtAsync(eposta, fikstur.DavetTokeni(eposta), parola);

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HataAsync(yanit, "Password")).Should().Be(mesaj);
        (await KabulEtAsync(eposta, fikstur.DavetTokeni(eposta))).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ParolasizKisi_YenidenDavetEdilebilir_IkinciHesapAcilmaz()
    {
        var eposta = KimlikFiksturu.YeniEposta();

        var ilk = await fikstur.DavetEtAsync(eposta);
        var ikinci = await fikstur.DavetEtAsync(eposta);

        ikinci.Should().Be(ilk);
        fikstur.Epostalar(eposta).Should().HaveCount(2);
    }

    [Fact]
    public async Task HesabiOlanKisi_IkinciFirmayaDavetEdilince_AyniHesapDoner_EpostaGitmez()
    {
        var eposta = await fikstur.KisiAsync();

        var sonuc = await fikstur.DavetEtAsync(eposta);

        sonuc.EmailSent.Should().BeFalse();
        sonuc.UserId.Should().Be((await fikstur.GirisAsync(eposta)).User.Id);
        fikstur.Epostalar(eposta).Should().ContainSingle();
    }

    private Task<HttpResponseMessage> KabulEtAsync(string eposta, string token, string parola = KimlikFiksturu.Parola) =>
        fikstur.GonderAsync("/api/auth/accept-invite", new { email = eposta, token, password = parola });

    private static Task<HttpResponseMessage> KabulEtAsync(HttpClient istemci, string eposta, string token) =>
        istemci.PostAsJsonAsync("/api/auth/accept-invite", new { email = eposta, token, password = KimlikFiksturu.Parola });

    private static async Task<string> HataAsync(HttpResponseMessage yanit, string alan) =>
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Errors[alan].Single();

    private sealed record Sorun(Dictionary<string, string[]> Errors);
}
