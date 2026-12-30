using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Common.Email;
using Ekipzen.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ekipzen.Tests.Integration.Kimlik;

public sealed class ParolaSifirlamaTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    private const string YeniParola = "Yepyeni-Parola-2";

    [Fact]
    public async Task BaglantiylaYeniParola_ButunOturumlariKapatir()
    {
        var eposta = await fikstur.KisiAsync();
        var telefon = await fikstur.GirisAsync(eposta);
        var bilgisayar = await fikstur.GirisAsync(eposta);

        var yanit = await fikstur.ParolaSifirlaAsync(eposta, await fikstur.SifirlamaTokeniAsync(eposta), YeniParola);

        yanit.StatusCode.Should().Be(HttpStatusCode.NoContent, "sıfırlama oturum açmaz");
        (await fikstur.YenileAsync(telefon.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.YenileAsync(bilgisayar.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.GirisDeneAsync(eposta, YeniParola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ParolaSifirlama_IkinciAdimiAtlatmaz()
    {
        var eposta = await fikstur.KisiAsync();
        var (telefon, _) = await fikstur.IkiAdimKurAsync(eposta);
        (await fikstur.ParolaSifirlaAsync(eposta, await fikstur.SifirlamaTokeniAsync(eposta), YeniParola))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var kodsuz = await fikstur.GirisDeneAsync(eposta, YeniParola);

        kodsuz.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await kodsuz.Content.ReadFromJsonAsync<Sorun>())!.Code.Should().Be("two_factor_required");
        (await fikstur.GirisDeneAsync(eposta, YeniParola, kod: await telefon.KodAsync()))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SifirlamaIstegi_HesabinVarOlupOlmadiginiSoylemez()
    {
        var davetli = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(davetli);
        var olmayan = KimlikFiksturu.YeniEposta();
        var kayitli = await fikstur.KisiAsync();

        foreach (var eposta in new[] { olmayan, davetli, kayitli })
        {
            var yanit = await fikstur.SifirlamaIsteAsync(eposta);
            yanit.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await yanit.Content.ReadAsStringAsync()).Should().BeEmpty();
        }

        // İstekler sırayla işlenir: sonuncunun e-postası çıktıysa öncekiler de işlenmiştir.
        await KimlikFiksturu.OlanaKadarAsync(() => fikstur.SifirlamaEpostalari(kayitli).Count == 1);
        fikstur.SifirlamaEpostalari(olmayan).Should().BeEmpty();
        fikstur.SifirlamaEpostalari(davetli).Should().BeEmpty("parolası olmayanın yolu davettir");
    }

    /// <summary>Yanıt gönderimi bekleseydi süresi, hesabın var olduğunu söylerdi.</summary>
    [Fact]
    public async Task SifirlamaIstegi_EpostaninGitmesiniBeklemez()
    {
        var eposta = await fikstur.KisiAsync();
        var durak = new Durak();
        await using var uygulama = fikstur.YeniUygulama(servisler: s =>
            s.AddSingleton<IEmailSender>(new DenemeEposta(durak.BekleAsync)));

        (await fikstur.SifirlamaIsteAsync(eposta, uygulama)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await durak.VarildiAsync();
        durak.Birak();
    }

    [Fact]
    public async Task EpostaGonderilemezse_SonrakiIstekYineGonderir()
    {
        var eposta = await fikstur.KisiAsync();
        var deneme = 0;
        await using var uygulama = fikstur.YeniUygulama(servisler: s =>
            s.AddSingleton<IEmailSender>(new DenemeEposta(() =>
                ++deneme == 1 ? throw new IOException("sunucu kapalı") : Task.CompletedTask)));

        (await fikstur.SifirlamaIsteAsync(eposta, uygulama)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fikstur.SifirlamaIsteAsync(eposta, uygulama)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await KimlikFiksturu.OlanaKadarAsync(() => Volatile.Read(ref deneme) == 2);
    }

    /// <summary>E-posta sunucusuna bağlanırken kapanan uygulamada arka iş hata vermeden biter; yoksa günlüğe yanlış alarm düşer.</summary>
    [Fact]
    public async Task EpostaYoldaykenKapanis_HataSayilmaz()
    {
        var eposta = await fikstur.KisiAsync();
        var durak = new Durak();
        await using var uygulama = fikstur.YeniUygulama(servisler: s => s.AddSingleton<IEmailSender>(new DenemeEposta(async () =>
        {
            await durak.BekleAsync();
            throw new EmailNotSentException(new OperationCanceledException());
        })));
        (await fikstur.SifirlamaIsteAsync(eposta, uygulama)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await durak.VarildiAsync();
        var gonderen = uygulama.Services.GetRequiredService<PasswordResetMailer>();

        var kapanis = gonderen.StopAsync(CancellationToken.None);
        durak.Birak();
        await kapanis;

        gonderen.ExecuteTask!.IsFaulted.Should().BeFalse();
    }

    [Fact]
    public async Task Baglanti_IkinciKezCalismaz()
    {
        var eposta = await fikstur.KisiAsync();
        var token = await fikstur.SifirlamaTokeniAsync(eposta);
        (await fikstur.ParolaSifirlaAsync(eposta, token, YeniParola)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await fikstur.ParolaSifirlaAsync(eposta, token, "Baska-Parola-33")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await fikstur.GirisDeneAsync(eposta, YeniParola)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AyniBaglantiAyniAndaIkiKezGelirse_YalnizBiriGecer()
    {
        var eposta = await fikstur.KisiAsync();
        var token = await fikstur.SifirlamaTokeniAsync(eposta);

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(i => fikstur.ParolaSifirlaAsync(eposta, token, $"Yepyeni-Parola-{i}")));

        yanitlar.Count(y => y.StatusCode == HttpStatusCode.NoContent).Should().Be(1);
        yanitlar.Count(y => y.StatusCode == HttpStatusCode.BadRequest).Should().Be(3);
    }

    [Fact]
    public async Task ParolaDegisince_BekleyenBaglantiGecersizOlur()
    {
        var eposta = await fikstur.KisiAsync();
        var token = await fikstur.SifirlamaTokeniAsync(eposta);
        var giris = await fikstur.GirisAsync(eposta);
        (await fikstur.ParolaDegistirAsync(YeniParola, giris.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await fikstur.ParolaSifirlaAsync(eposta, token, "Baska-Parola-33")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GecersizBaglanti_HesapOlsaDaOlmasaDaAyniMesajiAlir()
    {
        var kayitli = await fikstur.KisiAsync();
        var oteki = await fikstur.KisiAsync();
        var token = await fikstur.SifirlamaTokeniAsync(oteki);

        var baskasi = await fikstur.ParolaSifirlaAsync(kayitli, token, YeniParola);
        var olmayan = await fikstur.ParolaSifirlaAsync(KimlikFiksturu.YeniEposta(), token, YeniParola);

        baskasi.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HataAsync(baskasi, "Token")).Should().Be(await HataAsync(olmayan, "Token"));
    }

    [Fact]
    public async Task DavetVeSifirlamaBaglantilari_BirbirininYerineGecmez()
    {
        var davetli = KimlikFiksturu.YeniEposta();
        await fikstur.DavetEtAsync(davetli);
        var kayitli = await fikstur.KisiAsync();
        var sifirlama = await fikstur.SifirlamaTokeniAsync(kayitli);

        (await fikstur.ParolaSifirlaAsync(davetli, fikstur.DavetTokeni(davetli), YeniParola))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await fikstur.GonderAsync("/api/auth/accept-invite", new { email = kayitli, token = sifirlama, password = YeniParola }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ZayifParola_Reddedilir_VeBaglantiGecerliKalir()
    {
        var eposta = await fikstur.KisiAsync();
        var token = await fikstur.SifirlamaTokeniAsync(eposta);

        var yanit = await fikstur.ParolaSifirlaAsync(eposta, token, "Kisa-1");

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HataAsync(yanit, "NewPassword")).Should().Be("Parola en az 12 karakter olmalı.");
        (await fikstur.ParolaSifirlaAsync(eposta, token, YeniParola)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task SuresiDolanBaglanti_KabulEdilmez()
    {
        var eposta = await fikstur.KisiAsync();
        var token = await fikstur.SifirlamaTokeniAsync(eposta);
        await using var uygulama = fikstur.YeniUygulama(servisler: s =>
            s.PostConfigure<PasswordResetTokenOptions>(o => o.TokenLifespan = TimeSpan.FromSeconds(-1)));

        (await fikstur.GonderAsync("/api/auth/reset-password",
            new { email = eposta, token, newPassword = YeniParola }, uygulama: uygulama))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public void Baglanti_BirSaatGecerlidir() =>
        fikstur.Uygulama.Services.GetRequiredService<IOptions<PasswordResetTokenOptions>>().Value.TokenLifespan
            .Should().Be(TimeSpan.FromHours(1), "e-posta metni bir saat diyor");

    private static async Task<string> HataAsync(HttpResponseMessage yanit, string alan) =>
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Errors![alan].Single();

    private sealed record Sorun(string? Code, Dictionary<string, string[]>? Errors);

    private sealed class DenemeEposta(Func<Task> gonder) : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) => gonder();
    }
}
