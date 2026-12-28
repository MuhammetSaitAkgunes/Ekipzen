using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Tests.Integration.Platform;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>
/// Gerçek SQL Server üstünde çalışan uygulama. Davetler dosyaya yazılan e-postadan okunur;
/// testler kullanıcının izlediği yolun aynısını izler.
/// </summary>
public sealed class KimlikFiksturu : IAsyncLifetime
{
    public const string Parola = "Deneme-Parola-1";
    public const string OperatorAnahtari = "yalniz-test-icin-operator-anahtari-01";

    private readonly PlatformVeritabaniFiksturu _veritabani = new();
    private readonly string _klasor = Directory.CreateTempSubdirectory("ekipzen-kimlik-").FullName;

    public string BelgeKlasoru => Path.Combine(_klasor, "belgeler");

    public WebApplicationFactory<Program> Uygulama { get; private set; } = null!;

    public AyarliSaat Saat { get; } = new();

    public PlatformVeritabaniFiksturu Veritabani => _veritabani;

    public async Task InitializeAsync()
    {
        await _veritabani.InitializeAsync();
        Uygulama = YeniUygulama();
    }

    public async Task DisposeAsync()
    {
        await Uygulama.DisposeAsync();
        await _veritabani.DisposeAsync();
        Directory.Delete(_klasor, recursive: true);
    }

    /// <summary>Aynı veritabanı ve anahtar klasörüyle ayrı bir uygulama; yeniden başlatmanın karşılığıdır.</summary>
    public WebApplicationFactory<Program> YeniUygulama(
        Action<Dictionary<string, string>>? ayarla = null, Action<IServiceCollection>? servisler = null)
    {
        var ayarlar = new Dictionary<string, string>
        {
            ["ConnectionStrings:PlatformConnection"] = _veritabani.BaglantiDizesi,
            ["Jwt:Secret"] = "yalniz-test-icin-imza-anahtari-0123456789",
            ["App:BaseUrl"] = "https://ekipzen.test",
            ["Email:OutboxPath"] = Path.Combine(_klasor, "outbox"),
            ["DataProtection:KeysPath"] = Path.Combine(_klasor, "keys"),
            ["Documents:Path"] = BelgeKlasoru,
            ["RateLimiting:AuthPermitPerMinute"] = "100000",
            ["Operator:Key"] = OperatorAnahtari,
        };
        ayarla?.Invoke(ayarlar);

        return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            foreach (var (ad, deger) in ayarlar)
            {
                host.UseSetting(ad, deger);
            }

            host.ConfigureTestServices(kayitlar =>
            {
                kayitlar.AddSingleton<TimeProvider>(Saat);
                servisler?.Invoke(kayitlar);
            });
        });
    }

    public static string YeniEposta() => $"{Guid.NewGuid():N}@ornek.test";

    public async Task<InvitationResult> DavetEtAsync(string eposta, WebApplicationFactory<Program>? uygulama = null)
    {
        await using var kapsam = (uygulama ?? Uygulama).Services.CreateAsyncScope();
        return await kapsam.ServiceProvider.GetRequiredService<IInvitationService>()
            .InviteAsync("Ayşe Yılmaz", eposta, "Deneme Ltd.", CancellationToken.None);
    }

    public IReadOnlyList<EmailMessage> Epostalar(string eposta) =>
        Directory.Exists(Path.Combine(_klasor, "outbox"))
            ? Directory.GetFiles(Path.Combine(_klasor, "outbox"), "*.json")
                .Order()
                .Select(dosya => JsonSerializer.Deserialize<EmailMessage>(File.ReadAllText(dosya), JsonSerializerOptions.Web)!)
                .Where(ileti => ileti.To == eposta)
                .ToList()
            : [];

    /// <summary>Son davetteki bağlantıyı açan sayfanın okuyacağı token.</summary>
    public string DavetTokeni(string eposta) => BaglantiTokeni(Epostalar(eposta)[^1], "davet");

    private static string BaglantiTokeni(EmailMessage ileti, string sayfa)
    {
        var baglanti = new Uri(ileti.Body.Split('\n').Single(s => s.StartsWith("https://", StringComparison.Ordinal)).Trim());
        baglanti.GetLeftPart(UriPartial.Query).Should().Be($"https://ekipzen.test/{sayfa}", "token sunucuya giden kısımda olmamalı");

        var parcalar = baglanti.Fragment.TrimStart('#').Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        parcalar["email"].Should().Be(ileti.To);
        return parcalar["token"];
    }

    /// <summary>Davet edilip parolasını belirlemiş yeni bir kişi; e-postasını döner.</summary>
    public async Task<string> KisiAsync()
    {
        var eposta = YeniEposta();
        await DavetEtAsync(eposta);
        using var istemci = Uygulama.CreateClient();
        var yanit = await istemci.PostAsJsonAsync("/api/auth/accept-invite",
            new { email = eposta, token = DavetTokeni(eposta), password = Parola });
        yanit.EnsureSuccessStatusCode();
        return eposta;
    }

    public async Task<AuthResponse> GirisAsync(string eposta, string parola = Parola) =>
        await OkuAsync(await GirisDeneAsync(eposta, parola));

    public Task<HttpResponseMessage> GirisDeneAsync(
        string eposta, string parola, WebApplicationFactory<Program>? uygulama = null, string? kod = null) =>
        GonderAsync("/api/auth/login", new { email = eposta, password = parola, code = kod }, uygulama: uygulama);

    /// <summary>İki adımlı girişi kurar; kişinin telefonunu ve kurulumun açtığı oturumu döner.</summary>
    public async Task<(DogrulamaUygulamasi Telefon, AuthResponse Oturum)> IkiAdimKurAsync(string eposta)
    {
        var giris = await GirisAsync(eposta);
        var telefon = await AnahtarAlAsync(giris.AccessToken);
        return (telefon, await OkuAsync(await IkiAdimAcAsync(await telefon.KodAsync(), giris.AccessToken)));
    }

    /// <summary>Firma uçlarına girebilen oturum: kurulumu yapmış kişi.</summary>
    public async Task<AuthResponse> IkiAdimliGirisAsync(string eposta) => (await IkiAdimKurAsync(eposta)).Oturum;

    public async Task<DogrulamaUygulamasi> AnahtarAlAsync(string erisimTokeni)
    {
        var yanit = await AnahtarIsteAsync(erisimTokeni);
        yanit.IsSuccessStatusCode.Should().BeTrue(await yanit.Content.ReadAsStringAsync());
        return new DogrulamaUygulamasi((await yanit.Content.ReadFromJsonAsync<TwoFactorSetup>())!);
    }

    public Task<HttpResponseMessage> AnahtarIsteAsync(string? erisimTokeni) =>
        GonderAsync("/api/auth/two-factor/setup", new { }, erisimTokeni);

    public Task<HttpResponseMessage> IkiAdimAcAsync(string kod, string? erisimTokeni, string parola = Parola) =>
        GonderAsync("/api/auth/two-factor/enable", new { password = parola, code = kod }, erisimTokeni);

    public async Task<HttpResponseMessage> IkiAdimSifirlaAsync(
        string eposta, string? anahtar = OperatorAnahtari, WebApplicationFactory<Program>? uygulama = null)
    {
        using var istemci = (uygulama ?? Uygulama).CreateClient();
        if (anahtar is not null)
        {
            istemci.DefaultRequestHeaders.Add("X-Operator-Key", anahtar);
        }

        return await istemci.PostAsJsonAsync("/api/operator/kisiler/iki-adimli-giris/sifirla", new { email = eposta });
    }

    public Task<HttpResponseMessage> SifirlamaIsteAsync(string eposta, WebApplicationFactory<Program>? uygulama = null) =>
        GonderAsync("/api/auth/forgot-password", new { email = eposta }, uygulama: uygulama);

    /// <summary>Bağlantıyı ister ve arka planda gönderilen e-postayı bekler.</summary>
    public async Task<string> SifirlamaTokeniAsync(string eposta)
    {
        var onceki = SifirlamaEpostalari(eposta).Count;
        (await SifirlamaIsteAsync(eposta)).EnsureSuccessStatusCode();
        await OlanaKadarAsync(() => SifirlamaEpostalari(eposta).Count > onceki);
        return BaglantiTokeni(SifirlamaEpostalari(eposta)[^1], "parola-sifirla");
    }

    public List<EmailMessage> SifirlamaEpostalari(string eposta) =>
        Epostalar(eposta).Where(ileti => ileti.Subject == "Ekipzen parola sıfırlama").ToList();

    public Task<HttpResponseMessage> ParolaSifirlaAsync(string eposta, string token, string yeniParola) =>
        GonderAsync("/api/auth/reset-password", new { email = eposta, token, newPassword = yeniParola });

    public static async Task OlanaKadarAsync(Func<bool> kosul)
    {
        var son = DateTime.UtcNow.AddSeconds(30);
        while (!kosul())
        {
            DateTime.UtcNow.Should().BeBefore(son, "beklenen durum yarım dakikada oluşmalıydı");
            await Task.Delay(50);
        }
    }

    public async Task<int> AcikOturumSayisiAsync(string kisi)
    {
        await using var baglam = _veritabani.YeniBaglam();
        return await baglam.RefreshTokens.CountAsync(t => t.UserId == kisi && t.RevokedAtUtc == null);
    }

    public Task<HttpResponseMessage> YenileAsync(string yenilemeTokeni, WebApplicationFactory<Program>? uygulama = null) =>
        GonderAsync("/api/auth/refresh", new { refreshToken = yenilemeTokeni }, uygulama: uygulama);

    public Task<HttpResponseMessage> ParolaDegistirAsync(string yeniParola, string erisimTokeni) =>
        GonderAsync("/api/auth/change-password", new { currentPassword = Parola, newPassword = yeniParola }, erisimTokeni);

    public async Task<HttpResponseMessage> GonderAsync(
        string adres, object govde, string? erisimTokeni = null, WebApplicationFactory<Program>? uygulama = null)
    {
        using var istemci = (uygulama ?? Uygulama).CreateClient();
        if (erisimTokeni is not null)
        {
            istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", erisimTokeni);
        }

        return await istemci.PostAsJsonAsync(adres, govde);
    }

    public Task<HttpResponseMessage> BenKimimAsync(string? erisimTokeni) => GetirAsync("/api/me", erisimTokeni);

    public async Task<HttpResponseMessage> GetirAsync(
        string adres, string? erisimTokeni, WebApplicationFactory<Program>? uygulama = null)
    {
        using var istemci = (uygulama ?? Uygulama).CreateClient();
        if (erisimTokeni is not null)
        {
            istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", erisimTokeni);
        }

        return await istemci.GetAsync(adres);
    }

    public static async Task<AuthResponse> OkuAsync(HttpResponseMessage yanit)
    {
        yanit.IsSuccessStatusCode.Should().BeTrue(await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<AuthResponse>())!;
    }
}
