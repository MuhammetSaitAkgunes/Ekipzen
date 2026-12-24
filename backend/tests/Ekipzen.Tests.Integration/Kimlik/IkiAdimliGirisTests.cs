using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ekipzen.Application.Features.Auth;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Kimlik;

public sealed class IkiAdimliGirisTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    [Fact]
    public async Task KurulumdanKodluGirise_TamAkis()
    {
        var eposta = await fikstur.KisiAsync();
        var ilk = await fikstur.GirisAsync(eposta);
        ilk.User.TwoFactorEnabled.Should().BeFalse();

        var telefon = await fikstur.AnahtarAlAsync(ilk.AccessToken);
        telefon.Kurulum.AuthenticatorUri.Should().Be(
            $"otpauth://totp/Ekipzen:{Uri.EscapeDataString(eposta)}?secret={telefon.Kurulum.SharedKey}&issuer=Ekipzen&digits=6");
        var kurulan = await KimlikFiksturu.OkuAsync(
            await fikstur.IkiAdimAcAsync(await telefon.KodAsync(), ilk.AccessToken));
        kurulan.User.TwoFactorEnabled.Should().BeTrue();

        var kodsuz = await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola);
        kodsuz.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SorunAsync(kodsuz)).Code.Should().Be("two_factor_required");

        var giris = await KimlikFiksturu.OkuAsync(await GirAsync(eposta, await telefon.KodAsync()));
        giris.User.TwoFactorEnabled.Should().BeTrue();
        (await fikstur.YenileAsync(giris.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task IkiAdimliGirisAcilinca_EskiOturumlarKapanir()
    {
        var eposta = await fikstur.KisiAsync();
        var oteki = await fikstur.GirisAsync(eposta);
        var bu = await fikstur.GirisAsync(eposta);
        var telefon = await fikstur.AnahtarAlAsync(bu.AccessToken);

        var yeni = await KimlikFiksturu.OkuAsync(
            await fikstur.IkiAdimAcAsync(await telefon.KodAsync(), bu.AccessToken));

        (await fikstur.YenileAsync(oteki.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.YenileAsync(bu.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.YenileAsync(yeni.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Erişim token'ı, oturumu kapandıktan sonra da birkaç dakika geçerli görünür.</summary>
    [Fact]
    public async Task KapanmisOturumunErisimTokeni_YeniOturumAcamaz()
    {
        var eposta = await fikstur.KisiAsync();
        var eski = await fikstur.GirisAsync(eposta);
        await fikstur.IkiAdimKurAsync(eposta);

        (await fikstur.ParolaDegistirAsync("Yepyeni-Parola-2", eski.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.AnahtarIsteAsync(eski.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.IkiAdimAcAsync("123456", eski.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await fikstur.AcikOturumSayisiAsync(eski.User.Id)).Should().Be(1);
    }

    [Fact]
    public async Task KullanilmisKod_IkinciKezKabulEdilmez()
    {
        var eposta = await fikstur.KisiAsync();
        var giris = await fikstur.GirisAsync(eposta);
        var telefon = await fikstur.AnahtarAlAsync(giris.AccessToken);
        var kurulumKodu = await telefon.KodAsync();
        (await fikstur.IkiAdimAcAsync(kurulumKodu, giris.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        var girisKodu = await telefon.KodAsync();
        (await GirAsync(eposta, girisKodu)).StatusCode.Should().Be(HttpStatusCode.OK);

        foreach (var kod in new[] { kurulumKodu, girisKodu })
        {
            var yanit = await GirAsync(eposta, kod);
            yanit.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await SorunAsync(yanit)).Code.Should().Be("two_factor_invalid");
        }
    }

    [Fact]
    public async Task AyniKodlaAyniAndaGelenGirisler_YalnizBiriOturumAcar()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, oturum) = await fikstur.IkiAdimKurAsync(eposta);
        var kod = await telefon.KodAsync();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => GirAsync(eposta, kod)));

        yanitlar.Count(y => y.StatusCode == HttpStatusCode.OK).Should().Be(1);
        yanitlar.Count(y => y.StatusCode == HttpStatusCode.Unauthorized).Should().Be(3);
        (await fikstur.AcikOturumSayisiAsync(oturum.User.Id)).Should().Be(2, "kurulumun oturumu ve tek giriş");
    }

    /// <summary>Aynı kodun başka yazımı, kullanılmış kod denetiminden kaçmamalı.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("0123456")]
    [InlineData("+12345")]
    [InlineData(" 12345")]
    [InlineData("123456\n")]
    [InlineData("١٢٣٤٥٦")]
    public async Task AltiRakamOlmayanKod_Denenmeden_Reddedilir(string kod)
    {
        var yanit = await GirAsync(KimlikFiksturu.YeniEposta(), kod);

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SorunAsync(yanit)).Errors.Should().ContainKey("Code");
    }

    /// <summary>Anahtarı kişiden önce başkası istediyse, kişinin kurduğu anahtar onunki olmamalı.</summary>
    [Fact]
    public async Task HerKurulum_YeniAnahtarUretir_EskisiGecmez()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());
        var eski = await fikstur.AnahtarAlAsync(giris.AccessToken);
        var yeni = await fikstur.AnahtarAlAsync(giris.AccessToken);

        yeni.Kurulum.SharedKey.Should().NotBe(eski.Kurulum.SharedKey);
        (await fikstur.IkiAdimAcAsync(await eski.KodAsync(), giris.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await fikstur.IkiAdimAcAsync(await yeni.KodAsync(), giris.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task KurulmusHesapta_AnahtarDegismez()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, oturum) = await fikstur.IkiAdimKurAsync(eposta);

        (await fikstur.AnahtarIsteAsync(oturum.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await fikstur.IkiAdimAcAsync(await telefon.KodAsync(), oturum.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await GirAsync(eposta, await telefon.KodAsync())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ParolaYaDaKodHataliysa_KurulumBitmez()
    {
        var eposta = await fikstur.KisiAsync();
        var giris = await fikstur.GirisAsync(eposta);
        var telefon = await fikstur.AnahtarAlAsync(giris.AccessToken);

        var parola = await fikstur.IkiAdimAcAsync(await telefon.KodAsync(), giris.AccessToken, "Yanlis-Parola-1");
        var kod = await fikstur.IkiAdimAcAsync(telefon.YanlisKodlar().First(), giris.AccessToken);

        parola.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SorunAsync(parola)).Errors.Should().ContainKey("Password");
        kod.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SorunAsync(kod)).Errors.Should().ContainKey("Code");
        (await fikstur.YenileAsync(giris.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK, "oturum açık kalır");
        (await fikstur.GirisAsync(eposta)).User.TwoFactorEnabled.Should().BeFalse();
    }

    [Fact]
    public async Task Kurulum_OturumsuzYapilamaz()
    {
        (await fikstur.AnahtarIsteAsync(null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.IkiAdimAcAsync("123456", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task HataliParola_KodDogruOlsaDa_AyniMesajiAlir()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);

        var kurulu = await SorunAsync(await fikstur.GirisDeneAsync(eposta, "Yanlis-Parola-1", kod: await telefon.KodAsync()));
        var olmayan = await SorunAsync(await fikstur.GirisDeneAsync(KimlikFiksturu.YeniEposta(), "Yanlis-Parola-1", kod: "123456"));

        kurulu.Code.Should().BeNull();
        kurulu.Title.Should().Be(olmayan.Title);
    }

    /// <summary>Şifrenin açılabildiğini öteki testler gösterir: her kod denetimi anahtarı okur.</summary>
    [Fact]
    public async Task Anahtar_VeritabanindaSifreliDurur()
    {
        var (telefon, oturum) = await fikstur.IkiAdimKurAsync(await fikstur.KisiAsync());

        await using var baglam = fikstur.Veritabani.YeniBaglam();
        var kayit = await baglam.UserTokens.SingleAsync(t => t.UserId == oturum.User.Id);

        kayit.Value.Should().StartWith("CfDJ8", "Data Protection çıktısı böyle başlar")
            .And.NotContain(telefon.Kurulum.SharedKey);
    }

    [Fact]
    public async Task BaskaHesaptanKopyalananAnahtar_Acilmaz()
    {
        var (telefon, kaynak) = await fikstur.IkiAdimKurAsync(await fikstur.KisiAsync());
        var hedefEposta = await fikstur.KisiAsync();
        var (_, hedef) = await fikstur.IkiAdimKurAsync(hedefEposta);
        await TestSunucusu.CalistirAsync(fikstur.Veritabani.Ad,
            $"""
             UPDATE hedef SET Value = kaynak.Value
             FROM AspNetUserTokens hedef JOIN AspNetUserTokens kaynak ON kaynak.UserId = '{kaynak.User.Id}'
             WHERE hedef.UserId = '{hedef.User.Id}'
             """);

        (await GirAsync(hedefEposta, await telefon.KodAsync())).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task OperatorSifirlayinca_OturumlarKapanir_EskiTelefonGecmez_YenidenKurulur()
    {
        var eposta = await fikstur.KisiAsync();
        var (eskiTelefon, oturum) = await fikstur.IkiAdimKurAsync(eposta);

        (await fikstur.IkiAdimSifirlaAsync($" {eposta.ToUpperInvariant()} ")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await fikstur.YenileAsync(oturum.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var giris = await fikstur.GirisAsync(eposta);
        giris.User.TwoFactorEnabled.Should().BeFalse();
        (await fikstur.IkiAdimAcAsync(await eskiTelefon.KodAsync(), giris.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var (yeniTelefon, _) = await fikstur.IkiAdimKurAsync(eposta);
        (await GirAsync(eposta, await yeniTelefon.KodAsync())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OperatorSifirlamasi_YalnizOperatorAnahtariylaYapilir()
    {
        var eposta = await fikstur.KisiAsync();
        var (_, oturum) = await fikstur.IkiAdimKurAsync(eposta);

        (await fikstur.IkiAdimSifirlaAsync(eposta, anahtar: null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.IkiAdimSifirlaAsync(eposta, "yanlis-anahtar-yanlis-anahtar-yanlis"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.GonderAsync("/api/operator/kisiler/iki-adimli-giris/sifirla", new { email = eposta }, oturum.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await fikstur.YenileAsync(oturum.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OperatorSifirlamasi_OlmayanHesapta404_TekrarlanincaYineBasarilidir()
    {
        var eposta = await fikstur.KisiAsync();

        (await fikstur.IkiAdimSifirlaAsync(KimlikFiksturu.YeniEposta())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await fikstur.IkiAdimSifirlaAsync(eposta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fikstur.IkiAdimSifirlaAsync(eposta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private Task<HttpResponseMessage> GirAsync(string eposta, string kod) =>
        fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: kod);

    private static async Task<Sorun> SorunAsync(HttpResponseMessage yanit) =>
        (await yanit.Content.ReadFromJsonAsync<Sorun>(JsonSerializerOptions.Web))!;

    private sealed record Sorun(string? Title, string? Code, Dictionary<string, string[]>? Errors);
}
