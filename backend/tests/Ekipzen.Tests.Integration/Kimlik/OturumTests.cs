using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Features.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Ekipzen.Tests.Integration.Kimlik;

public sealed class OturumTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    [Fact]
    public async Task DavettenCikisa_TamAkis()
    {
        var eposta = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(eposta);

        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "davet kabul edilmeden giriş yapılamaz");

        (await fikstur.GonderAsync("/api/auth/accept-invite",
                new { email = eposta, token = fikstur.DavetTokeni(eposta), password = KimlikFiksturu.Parola }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var giris = await fikstur.GirisAsync(eposta);
        var ben = await (await fikstur.BenKimimAsync(giris.AccessToken)).Content.ReadFromJsonAsync<UserDto>();
        ben.Should().Be(new UserDto(giris.User.Id, "Ayşe Yılmaz", eposta, TwoFactorEnabled: false, TwoFactorRequired: true));

        var yeni = await KimlikFiksturu.OkuAsync(await fikstur.YenileAsync(giris.RefreshToken));
        (await fikstur.BenKimimAsync(yeni.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await fikstur.GonderAsync("/api/auth/logout", new { refreshToken = yeni.RefreshToken }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fikstur.YenileAsync(yeni.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ErisimTokeni_YalnizKimligiVeOturumuTasir()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());

        var token = new JsonWebToken(giris.AccessToken);

        token.Subject.Should().Be(giris.User.Id);
        token.Claims.Select(c => c.Type).Should().BeEquivalentTo("sub", "sid", "iss", "aud", "iat", "nbf", "exp");
    }

    [Fact]
    public async Task TokensizVeBozukTokenliIstek_401Alir()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());

        (await fikstur.BenKimimAsync(null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.BenKimimAsync(giris.AccessToken[..^4] + "AAAA")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task YenilemeTokeni_VeritabanindaHamHaliyleDurmaz()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());

        await using var baglam = fikstur.Veritabani.YeniBaglam();
        var kayit = await baglam.RefreshTokens.SingleAsync(t => t.UserId == giris.User.Id);

        kayit.TokenHash.Should().HaveLength(64).And.NotBe(giris.RefreshToken);
    }

    [Fact]
    public async Task KullanilmisYenilemeTokeni_TekrarGelirse_YalnizOOturumKapanir()
    {
        var eposta = await fikstur.KisiAsync();
        var telefon = await fikstur.GirisAsync(eposta);
        var bilgisayar = await fikstur.GirisAsync(eposta);
        var yeni = await KimlikFiksturu.OkuAsync(await fikstur.YenileAsync(bilgisayar.RefreshToken));

        (await fikstur.YenileAsync(bilgisayar.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await fikstur.YenileAsync(yeni.RefreshToken)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "token'ı kimin çaldığı bilinemez, oturum iki tarafa da kapanır");
        (await fikstur.YenileAsync(telefon.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AyniTokenlaAyniAndaGelenYenilemeler_EnCokBirYeniOturumTokeniUretir()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => fikstur.YenileAsync(giris.RefreshToken)));

        yanitlar.Count(y => y.StatusCode == HttpStatusCode.OK).Should().Be(1);
        yanitlar.Count(y => y.StatusCode == HttpStatusCode.Unauthorized).Should().Be(7);
        await using var baglam = fikstur.Veritabani.YeniBaglam();
        (await baglam.RefreshTokens.CountAsync(t => t.UserId == giris.User.Id && t.RevokedAtUtc == null))
            .Should().Be(0, "tekrar kullanım oturumun tamamını kapatır");
    }

    [Fact]
    public async Task Cikis_EskiTokenlaDaOturumuKapatir_VeTekrarlanabilir()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());
        var yeni = await KimlikFiksturu.OkuAsync(await fikstur.YenileAsync(giris.RefreshToken));

        for (var i = 0; i < 2; i++)
        {
            (await fikstur.GonderAsync("/api/auth/logout", new { refreshToken = giris.RefreshToken }))
                .StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        (await fikstur.YenileAsync(yeni.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task HataliGiris_HesabinVarOlupOlmadiginiSoylemez()
    {
        var kayitli = await fikstur.KisiAsync();
        var davetli = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(davetli);

        var mesajlar = new List<string?>();
        foreach (var eposta in new[] { kayitli, davetli, KimlikFiksturu.YeniEposta() })
        {
            var yanit = await fikstur.GirisDeneAsync(eposta, "Yanlis-Parola-1");
            yanit.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            mesajlar.Add((await yanit.Content.ReadFromJsonAsync<Sorun>())!.Title);
        }

        mesajlar.Distinct().Should().ContainSingle();
    }

    [Fact]
    public async Task Giris_EpostaninHarfBuyuklugunuOnemsemez()
    {
        var eposta = await fikstur.KisiAsync();

        (await fikstur.GirisDeneAsync($" {eposta.ToUpperInvariant()} ", KimlikFiksturu.Parola))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ParolaDegisince_ButunOturumlarKapanir_CagiranaYenisiAcilir()
    {
        const string yeniParola = "Yepyeni-Parola-2";
        var eposta = await fikstur.KisiAsync();
        var oteki = await fikstur.GirisAsync(eposta);
        var bu = await fikstur.GirisAsync(eposta);

        var yeni = await KimlikFiksturu.OkuAsync(await fikstur.GonderAsync("/api/auth/change-password",
            new { currentPassword = KimlikFiksturu.Parola, newPassword = yeniParola }, bu.AccessToken));

        (await fikstur.YenileAsync(oteki.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.YenileAsync(bu.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.YenileAsync(yeni.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.GirisDeneAsync(eposta, yeniParola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Yanlis-Parola-1", "Yepyeni-Parola-2", "CurrentPassword")]
    [InlineData(KimlikFiksturu.Parola, "kisa", "NewPassword")]
    [InlineData(KimlikFiksturu.Parola, KimlikFiksturu.Parola, "NewPassword")]
    public async Task ParolaDegistirme_Reddedilirse_OturumVeParolaAynenKalir(string mevcut, string yeni, string alan)
    {
        var eposta = await fikstur.KisiAsync();
        var giris = await fikstur.GirisAsync(eposta);

        var yanit = await fikstur.GonderAsync("/api/auth/change-password",
            new { currentPassword = mevcut, newPassword = yeni }, giris.AccessToken);

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Errors.Should().ContainKey(alan);
        (await fikstur.YenileAsync(giris.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ParolaDegistirme_OturumsuzYapilamaz()
    {
        var yanit = await fikstur.GonderAsync("/api/auth/change-password",
            new { currentPassword = KimlikFiksturu.Parola, newPassword = "Yepyeni-Parola-2" });

        yanit.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Herkese açık bir uç eklemek bilinçli bir karar olmalı: bu liste elle güncellenir.</summary>
    [Fact]
    public void HerkeseAcikUclar_YalnizBunlardir()
    {
        var acik = fikstur.Uygulama.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(uc => uc.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(uc => uc.RoutePattern.RawText!.TrimStart('/'));

        acik.Should().BeEquivalentTo(
            "api/auth/login", "api/auth/refresh", "api/auth/logout", "api/auth/accept-invite",
            "api/auth/forgot-password", "api/auth/reset-password", "health");
    }

    [Fact]
    public async Task KayitUcuYok()
    {
        var giris = await fikstur.GirisAsync(await fikstur.KisiAsync());

        (await fikstur.GonderAsync("/api/auth/register", new { }, giris.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task KimlikUclari_DakikalikSiniriAsinca_429Doner()
    {
        await using var uygulama = fikstur.YeniUygulama(ayarlar => ayarlar["RateLimiting:AuthPermitPerMinute"] = "2");
        using var istemci = uygulama.CreateClient();

        var kodlar = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            kodlar.Add((await istemci.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "yok" })).StatusCode);
        }

        kodlar.Should().Equal(HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests);
    }

    private sealed record Sorun(string? Title, Dictionary<string, string[]>? Errors);
}
