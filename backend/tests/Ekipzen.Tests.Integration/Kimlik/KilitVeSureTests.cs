using System.Net;
using Ekipzen.Application.Features.Auth;
using FluentAssertions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>Saati ileri alan testler ayrı sınıfta: kayan saat öteki testlerin token'larını bozardı.</summary>
public sealed class KilitVeSureTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    private const string Yanlis = "Yanlis-Parola-1";

    [Fact]
    public async Task BesHataliDeneme_HesabiKilitler_SureDoluncaAcilir()
    {
        var eposta = await fikstur.KisiAsync();
        for (var i = 0; i < 5; i++)
        {
            await fikstur.GirisDeneAsync(eposta, Yanlis);
        }

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "kilitliyken doğru parola da kabul edilmez");

        fikstur.Saat.IleriAl(TimeSpan.FromMinutes(5));

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task KilitliykenGelenDenemeler_KilidiUzatmaz()
    {
        var eposta = await fikstur.KisiAsync();
        for (var i = 0; i < 5; i++)
        {
            await fikstur.GirisDeneAsync(eposta, Yanlis);
        }

        fikstur.Saat.IleriAl(TimeSpan.FromMinutes(4));
        for (var i = 0; i < 5; i++)
        {
            await fikstur.GirisDeneAsync(eposta, Yanlis);
        }

        fikstur.Saat.IleriAl(TimeSpan.FromMinutes(1));

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DogruGiris_HataSayaciniSifirlar()
    {
        var eposta = await fikstur.KisiAsync();

        for (var tur = 0; tur < 2; tur++)
        {
            for (var i = 0; i < 4; i++)
            {
                await fikstur.GirisDeneAsync(eposta, Yanlis);
            }

            (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task AyniAndaGelenHataliDenemeler_TekTekSayilir()
    {
        var eposta = await fikstur.KisiAsync();

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => fikstur.GirisDeneAsync(eposta, Yanlis)));

        await using var baglam = fikstur.Veritabani.YeniBaglam();
        (await baglam.Users.SingleAsync(u => u.Email == eposta)).AccessFailedCount.Should().Be(4);
    }

    [Fact]
    public async Task ParolaDegistirirkenHataliDenemeler_DeKilitler()
    {
        var eposta = await fikstur.KisiAsync();
        var oturum = DogrulamaUygulamasi.Oturum(await fikstur.GirisAsync(eposta));
        await using var kapsam = fikstur.Uygulama.Services.CreateAsyncScope();
        var kimlik = kapsam.ServiceProvider.GetRequiredService<IIdentityService>();

        for (var i = 0; i < 5; i++)
        {
            var dene = () => kimlik.ChangePasswordAsync(oturum, Yanlis, "Yepyeni-Parola-2", CancellationToken.None);
            await dene.Should().ThrowAsync<ValidationException>();
        }

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task YenilenmeyenOturum_YediGundeBiter()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());

        fikstur.Saat.IleriAl(TimeSpan.FromDays(7));

        (await fikstur.YenileAsync(giris.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DuzenliYenilenenOturum_OtuzuncuGundeBiter()
    {
        var oturum = await fikstur.GirisAsync(await fikstur.KisiAsync());
        for (var gun = 5; gun < 30; gun += 5)
        {
            fikstur.Saat.IleriAl(TimeSpan.FromDays(5));
            oturum = await KimlikFiksturu.OkuAsync(await fikstur.YenileAsync(oturum.RefreshToken));
        }

        fikstur.Saat.IleriAl(TimeSpan.FromDays(5));

        (await fikstur.YenileAsync(oturum.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Araya giren yeni giriş, bitmemiş oturumların eski kayıtlarını silmemeli.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KullanilmisToken_SuresiDolduktanSonraGelse_DeOturumuKapatir(bool arayaGirisGirer)
    {
        var eposta = await fikstur.KisiAsync();
        var ilk = await fikstur.GirisAsync(eposta);
        fikstur.Saat.IleriAl(TimeSpan.FromDays(4));
        var ikinci = await KimlikFiksturu.OkuAsync(await fikstur.YenileAsync(ilk.RefreshToken));
        fikstur.Saat.IleriAl(TimeSpan.FromDays(4));
        if (arayaGirisGirer)
        {
            await fikstur.GirisAsync(eposta);
        }

        (await fikstur.YenileAsync(ilk.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await fikstur.YenileAsync(ikinci.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task BitmisOturumunKayitlari_SonrakiGiristeSilinir()
    {
        var eposta = await fikstur.KisiAsync();
        var eski = await fikstur.GirisAsync(eposta);
        fikstur.Saat.IleriAl(TimeSpan.FromDays(30));

        await fikstur.GirisAsync(eposta);

        await using var baglam = fikstur.Veritabani.YeniBaglam();
        (await baglam.RefreshTokens.CountAsync(t => t.UserId == eski.User.Id)).Should().Be(1);
    }

    [Fact]
    public async Task ParolaSifirlama_ParolaKilidiniAcar()
    {
        const string yeniParola = "Yepyeni-Parola-2";
        var eposta = await fikstur.KisiAsync();
        for (var i = 0; i < 5; i++)
        {
            await fikstur.GirisDeneAsync(eposta, Yanlis);
        }

        (await fikstur.ParolaSifirlaAsync(eposta, await fikstur.SifirlamaTokeniAsync(eposta), yeniParola))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await fikstur.GirisDeneAsync(eposta, yeniParola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ArtArdaSifirlamaIstegi_BesDakikadaBirEpostaGonderir()
    {
        var eposta = await fikstur.KisiAsync();
        var sonraki = await fikstur.KisiAsync();
        await fikstur.SifirlamaTokeniAsync(eposta);

        await fikstur.SifirlamaIsteAsync(eposta);
        await fikstur.SifirlamaTokeniAsync(sonraki);
        fikstur.SifirlamaEpostalari(eposta).Should().ContainSingle();

        fikstur.Saat.IleriAl(TimeSpan.FromMinutes(5));
        await fikstur.SifirlamaTokeniAsync(eposta);
    }
}
