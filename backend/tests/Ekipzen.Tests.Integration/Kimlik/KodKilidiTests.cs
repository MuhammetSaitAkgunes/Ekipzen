using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Kimlik;

public sealed class KodKilidiTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    [Fact]
    public async Task BesHataliKod_GirisiKilitler_ParolaSifirlamakAcmaz_SureDoluncaAcilir()
    {
        const string yeniParola = "Yepyeni-Parola-2";
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);
        await HataliKodlarAsync(eposta, telefon, 5);
        var kod = await telefon.KodAsync();

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: kod)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "kilitliyken doğru kod da kabul edilmez");

        (await fikstur.ParolaSifirlaAsync(eposta, await fikstur.SifirlamaTokeniAsync(eposta), yeniParola))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fikstur.GirisDeneAsync(eposta, yeniParola, kod: kod)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "parolayı sıfırlamak yeni kod denemesi kazandırmaz");

        await KilidiGeriAlAsync(eposta, dakika: 14);
        (await fikstur.GirisDeneAsync(eposta, yeniParola, kod: kod)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        await KilidiGeriAlAsync(eposta, dakika: 1);

        (await fikstur.GirisDeneAsync(eposta, yeniParola, kod: kod)).StatusCode
            .Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Parolayı bilen biri, araya kodsuz giriş sokarak kod denemelerini sıfırlayamaz.</summary>
    [Fact]
    public async Task DogruParolaKodsuzGelince_KodSayaciSifirlanmaz()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);
        await HataliKodlarAsync(eposta, telefon, 4);
        await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola);
        await HataliKodlarAsync(eposta, telefon, 1);

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: await telefon.KodAsync()))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DogruKod_KodSayaciniSifirlar()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);

        for (var tur = 0; tur < 2; tur++)
        {
            await HataliKodlarAsync(eposta, telefon, 4);
            (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: await telefon.KodAsync()))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task AyniAndaGelenHataliKodlar_TekTekSayilir()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);

        await Task.WhenAll(telefon.YanlisKodlar().Take(4)
            .Select(kod => fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: kod)));

        await using var baglam = fikstur.Veritabani.YeniBaglam();
        (await baglam.Users.SingleAsync(u => u.Email == eposta)).TwoFactorFailedCount.Should().Be(4);
    }

    [Fact]
    public async Task OperatorSifirlamasi_KodKilidiniDeAcar()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);
        await HataliKodlarAsync(eposta, telefon, 5);
        (await fikstur.IkiAdimSifirlaAsync(eposta)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var (yeniTelefon, _) = await fikstur.IkiAdimKurAsync(eposta);

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: await yeniTelefon.KodAsync()))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task HataliKodlarAsync(string eposta, DogrulamaUygulamasi telefon, int adet)
    {
        foreach (var kod in telefon.YanlisKodlar().Take(adet))
        {
            (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, kod: kod))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    /// <summary>Saati ileri almanın karşılığı; saat kaysaydı kurulumun erişim token'ları geçersiz olurdu.</summary>
    private Task KilidiGeriAlAsync(string eposta, int dakika) => TestSunucusu.CalistirAsync(
        fikstur.Veritabani.Ad,
        $"UPDATE AspNetUsers SET TwoFactorLockoutEnd = DATEADD(minute, -{dakika}, TwoFactorLockoutEnd) WHERE Email = N'{eposta}'");
}
