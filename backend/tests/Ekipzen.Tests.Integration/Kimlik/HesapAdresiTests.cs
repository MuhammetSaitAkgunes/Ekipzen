using System.Net;
using System.Net.Http.Json;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>Hesap, e-posta adresiyle bulunur: aynı adres hep aynı hesaptır, başka adres hiçbir zaman değildir.</summary>
public sealed class HesapAdresiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    [Theory]
    [InlineData("ofısım", "ofisim")]
    [InlineData("straße", "strasse")]
    [InlineData("ｏｆｉｓ", "ofis")]
    [InlineData("ofi\u1B05s", "ofis")]
    [InlineData("ofís", "ofis")]
    public async Task BaskaYazilanAdres_BaskaHesaptir(string ilk, string ikinci)
    {
        var kisi = Guid.NewGuid().ToString("N");

        var a = await fikstur.Kimlik.DavetEtAsync($"{kisi}@{ilk}.test");
        var b = await fikstur.Kimlik.DavetEtAsync($"{kisi}@{ikinci}.test");

        b.UserId.Should().NotBe(a.UserId);
    }

    [Fact]
    public async Task BuyukKucukHarf_AyniHesaptir()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var buyuk = eposta.ToUpperInvariant();

        (await fikstur.Kimlik.GirisAsync(buyuk)).User.Email.Should().Be(eposta);
        (await fikstur.Kimlik.DavetEtAsync(buyuk)).EmailSent.Should().BeFalse("parolalı hesabı zaten var");
        (await fikstur.Kimlik.SifirlamaIsteAsync(buyuk)).EnsureSuccessStatusCode();
        await KimlikFiksturu.OlanaKadarAsync(() => fikstur.Kimlik.SifirlamaEpostalari(eposta).Count == 1);
    }

    /// <summary>Hesap açan üç yol da aynı kuralı uygular; reddedilen istek hesap açmaz, e-posta göndermez.</summary>
    [Theory]
    [InlineData("kişi@ornek.test")]
    [InlineData("kisi@ornek\u0131.test")]
    [InlineData("ki\u017Fi@ornek.test")]
    [InlineData("ki si@ornek.test")]
    [InlineData("kisi@ornek.test,oteki.test")]
    [InlineData("<kisi@ornek.test>")]
    [InlineData("\"kisi\"@ornek.test")]
    [InlineData("kisi(a)@ornek.test")]
    [InlineData("kisi;a@ornek.test")]
    [InlineData("kisi:a@ornek.test")]
    public async Task HesapAcilacakAdres_YalnizSadeAsciiOlabilir(string eposta)
    {
        var yetkili = await FirmaAsync();
        var hesaplar = await HesapSayisiAsync();

        HttpResponseMessage[] yanitlar =
        [
            await yetkili.DavetAsync(await yetkili.PersonelEkleAsync(), eposta),
            await fikstur.MusavirIsteAsync(yetkili.Firma.Id, eposta),
            await fikstur.KurAsync(FirmaFiksturu.YeniVeritabaniAdi(), eposta: eposta),
        ];

        yanitlar.Select(y => y.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.BadRequest);
        var alanlar = await Task.WhenAll(yanitlar.Select(y => y.Content.ReadFromJsonAsync<Calisan.Sorun>()));
        alanlar.SelectMany(s => s!.Errors!.Keys).Should().Equal("Email", "Email", "AdminEmail");
        (await HesapSayisiAsync()).Should().Be(hesaplar);
        fikstur.Kimlik.Epostalar(eposta).Should().BeEmpty();
    }

    private static Calisan.FirmaTarafi? _firma;

    private async Task<Calisan.FirmaTarafi> FirmaAsync() => _firma ??= await Calisan.FirmaTarafi.YetkiliAsync(fikstur);

    private async Task<int> HesapSayisiAsync()
    {
        await using PlatformDbContext platform = fikstur.Kimlik.Veritabani.YeniBaglam();
        return await platform.Users.CountAsync();
    }
}
