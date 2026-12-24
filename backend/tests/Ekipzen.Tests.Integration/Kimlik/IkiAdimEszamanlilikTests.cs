using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Infrastructure.Platform;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>
/// Kurulum, operatör sıfırlaması ve parola sıfırlama; giriş ya da yenileme sürerken. Sıra rastlantıya
/// bırakılmaz, süren istek belli bir noktada bekletilir.
/// </summary>
public sealed class IkiAdimEszamanlilikTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    private const string YeniParola = "Yepyeni-Parola-2";

    /// <summary>Öteki isteğin ilerleyebildiği yere kadar gitmesi ya da kilitte beklemeye başlaması için.</summary>
    private static readonly TimeSpan IlerlemePayi = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task KurulumBiterken_ParolasiDogrulanmisKodsuzGiris_OturumAcamaz()
    {
        var eposta = await fikstur.KisiAsync();
        var oturum = await fikstur.GirisAsync(eposta);
        var telefon = await fikstur.AnahtarAlAsync(oturum.AccessToken);
        var durak = new Durak();
        await using var uygulama = HashteBekleten(durak);

        var giris = Task.Run(() => fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, uygulama));
        await durak.VarildiAsync();
        (await fikstur.IkiAdimAcAsync(await telefon.KodAsync(), oturum.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        durak.Birak();

        var yanit = await giris;
        yanit.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Code.Should().Be("two_factor_required");
        (await fikstur.AcikOturumSayisiAsync(oturum.User.Id)).Should().Be(1);
    }

    [Fact]
    public async Task ParolaSifirlanirken_EskiParolaylaSurenGiris_OturumAcamaz()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, oturum) = await fikstur.IkiAdimKurAsync(eposta);
        var token = await fikstur.SifirlamaTokeniAsync(eposta);
        var kod = await telefon.KodAsync();
        var durak = new Durak();
        await using var uygulama = HashteBekleten(durak);

        var giris = Task.Run(() => fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, uygulama, kod));
        await durak.VarildiAsync();
        (await fikstur.ParolaSifirlaAsync(eposta, token, YeniParola)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        durak.Birak();

        (await giris).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.AcikOturumSayisiAsync(oturum.User.Id)).Should().Be(0);
    }

    /// <summary>Sıfırlama kişiyi kilitten önce okur; arada dolan kod kilidini eski haliyle ezmemeli.</summary>
    [Fact]
    public async Task ParolaSifirlanirken_DolanKodKilidi_Kaybolmaz()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);
        var token = await fikstur.SifirlamaTokeniAsync(eposta);
        var durak = new Durak();
        await using var uygulama = KilittenOnceBekleten(durak);

        var sifirlama = Task.Run(() => fikstur.GonderAsync("/api/auth/reset-password",
            new { email = eposta, token, newPassword = YeniParola }, uygulama: uygulama));
        await durak.VarildiAsync();
        foreach (var kod in telefon.YanlisKodlar().Take(5))
        {
            await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: kod);
        }

        durak.Birak();
        (await sifirlama).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await fikstur.GirisDeneAsync(eposta, YeniParola, kod: await telefon.KodAsync()))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OperatorSifirlarken_ParolaDegisirse_SifirlamaYineTamamlanir()
    {
        var eposta = await fikstur.KisiAsync();
        var (_, oturum) = await fikstur.IkiAdimKurAsync(eposta);
        var durak = new Durak();
        await using var uygulama = KilittenOnceBekleten(durak);

        var sifirlama = Task.Run(() => fikstur.IkiAdimSifirlaAsync(eposta, uygulama: uygulama));
        await durak.VarildiAsync();
        (await fikstur.ParolaDegistirAsync(YeniParola, oturum.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        durak.Birak();

        (await sifirlama).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fikstur.AcikOturumSayisiAsync(oturum.User.Id)).Should().Be(0);
        (await fikstur.GirisAsync(eposta, YeniParola)).User.TwoFactorEnabled.Should().BeFalse();
    }

    [Theory]
    [InlineData("giris", "kurulum")]
    [InlineData("yenileme", "kurulum")]
    [InlineData("giris", "operator")]
    [InlineData("yenileme", "operator")]
    [InlineData("giris", "parola")]
    [InlineData("yenileme", "parola")]
    public async Task HesapIslemi_SurenOturumIsleminiBekler_VeActigiOturumuKapatir(string suren, string hesapIslemi)
    {
        var (eposta, oturum, kod, islem) = await HazirlaAsync(hesapIslemi);
        var durak = new Durak();
        await using var uygulama = fikstur.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(new YeniOturumKaydiniBekleten(durak))));

        var bekleyen = Task.Run(() => suren == "giris"
            ? fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, uygulama, kod)
            : fikstur.YenileAsync(oturum.RefreshToken, uygulama));
        await durak.VarildiAsync();
        var sonraki = Task.Run(islem);
        await Task.WhenAny(sonraki, Task.Delay(IlerlemePayi));
        durak.Birak();

        var bekleyenYanit = await bekleyen;
        bekleyenYanit.StatusCode.Should().Be(HttpStatusCode.OK);
        (await sonraki).IsSuccessStatusCode.Should().BeTrue();

        var acilan = await KimlikFiksturu.OkuAsync(bekleyenYanit);
        (await fikstur.AcikOturumSayisiAsync(oturum.User.Id)).Should().Be(hesapIslemi == "kurulum" ? 1 : 0);
        (await fikstur.YenileAsync(acilan.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Hepsi aynı kişinin satırlarına dokunur; kilit sırası tutmasaydı biri 500 alırdı.</summary>
    [Fact]
    public async Task ButunHesapIslemleriAyniAndaGelirse_HicbiriHataVermez()
    {
        for (var tur = 0; tur < 5; tur++)
        {
            var eposta = await fikstur.KisiAsync();
            var (telefon, oturum) = await fikstur.IkiAdimKurAsync(eposta);
            var token = await fikstur.SifirlamaTokeniAsync(eposta);
            var kod = await telefon.KodAsync();

            var yanitlar = await Task.WhenAll(
                fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: kod),
                fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: "000000"),
                fikstur.GirisDeneAsync(eposta, "Yanlis-Parola-1"),
                fikstur.YenileAsync(oturum.RefreshToken),
                fikstur.ParolaDegistirAsync(YeniParola, oturum.AccessToken),
                fikstur.ParolaSifirlaAsync(eposta, token, "Baska-Parola-33"),
                fikstur.IkiAdimSifirlaAsync(eposta),
                fikstur.AnahtarIsteAsync(oturum.AccessToken),
                fikstur.GonderAsync("/api/auth/logout", new { refreshToken = oturum.RefreshToken }));

            yanitlar.Should().OnlyContain(y => (int)y.StatusCode < 500);
        }
    }

    private WebApplicationFactory<Program> HashteBekleten(Durak durak) =>
        fikstur.YeniUygulama(servisler: s => s.AddSingleton<IPasswordHasher<PlatformUser>>(new BekletenHasher(durak)));

    private WebApplicationFactory<Program> KilittenOnceBekleten(Durak durak) =>
        fikstur.YeniUygulama(servisler: s => s.ConfigureDbContext<PlatformDbContext>(o =>
            o.AddInterceptors(new KisiKilidiniBekleten(durak))));

    /// <summary>Kurulum yapılmamış, öteki ikisi yapılmış bir hesap ister.</summary>
    private async Task<(string Eposta, AuthResponse Oturum, string? Kod, Func<Task<HttpResponseMessage>> Islem)>
        HazirlaAsync(string hesapIslemi)
    {
        var eposta = await fikstur.KisiAsync();
        if (hesapIslemi == "kurulum")
        {
            var kuran = await fikstur.GirisAsync(eposta);
            var yeniTelefon = await fikstur.AnahtarAlAsync(kuran.AccessToken);
            var ilkKod = await yeniTelefon.KodAsync();
            return (eposta, await fikstur.GirisAsync(eposta), null, () => fikstur.IkiAdimAcAsync(ilkKod, kuran.AccessToken));
        }

        var (telefon, oturum) = await fikstur.IkiAdimKurAsync(eposta);
        var kod = await telefon.KodAsync();
        if (hesapIslemi == "operator")
        {
            return (eposta, oturum, kod, () => fikstur.IkiAdimSifirlaAsync(eposta));
        }

        var token = await fikstur.SifirlamaTokeniAsync(eposta);
        return (eposta, oturum, kod, () => fikstur.ParolaSifirlaAsync(eposta, token, YeniParola));
    }

    private sealed record Sorun(string? Code);
}
