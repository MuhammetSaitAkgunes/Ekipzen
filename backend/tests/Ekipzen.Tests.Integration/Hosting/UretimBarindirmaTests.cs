using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Ekipzen.Api.Hosting;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ekipzen.Tests.Integration.Hosting;

/// <summary>Üretim ortamının anahtar klasörü ve HTTP hattı; SQL ve SMTP'ye bağlanmaz.</summary>
public sealed class UretimBarindirmaTests : IDisposable
{
    private const string SertifikaParolasi = "yalniz-test";

    private readonly string _kok = Directory.CreateTempSubdirectory("ekipzen-uretim-").FullName;
    private readonly Dictionary<string, string?> _ayarlar;

    public UretimBarindirmaTests()
    {
        Directory.CreateDirectory(Path.Combine(_kok, "keys"));
        var sertifika = Path.Combine(_kok, "test.pfx");
        using var rsa = RSA.Create(2048);
        SertifikaYaz(sertifika, new CertificateRequest("CN=test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        _ayarlar = new()
        {
            ["DataProtection:KeysPath"] = Path.Combine(_kok, "keys"),
            ["DataProtection:CertificatePath"] = sertifika,
            ["DataProtection:CertificatePassword"] = SertifikaParolasi,
        };
    }

    [Fact]
    public async Task Anahtarlar_DiskteSifreliDurur_VeYeniYayinKlasorundeAcilir()
    {
        string korunan;
        await using (var eski = await BaslatAsync("yayin-1"))
        {
            korunan = Koruyucu(eski).Protect("deneme");
        }

        File.ReadAllText(Directory.GetFiles(_ayarlar["DataProtection:KeysPath"]!, "*.xml").Single())
            .Should().Contain("EncryptedData").And.NotContain("<masterKey");

        await using var yeni = await BaslatAsync("yayin-2");
        Koruyucu(yeni).Unprotect(korunan).Should().Be("deneme");
    }

    [Fact]
    public async Task AnahtarKlasoruYoksa_SessizceAcilmaz_UygulamaBaslamaz()
    {
        Directory.Delete(_ayarlar["DataProtection:KeysPath"]!);

        var baslat = () => BaslatAsync("yayin");

        await baslat.Should().ThrowAsync<InvalidOperationException>().WithMessage("*KeysPath*");
        Directory.Exists(_ayarlar["DataProtection:KeysPath"]!).Should().BeFalse();
    }

    [Fact]
    public async Task RsaOlmayanSertifika_Reddedilir()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        SertifikaYaz(_ayarlar["DataProtection:CertificatePath"]!, new CertificateRequest("CN=test", ec, HashAlgorithmName.SHA256));

        var baslat = () => BaslatAsync("yayin");

        await baslat.Should().ThrowAsync<InvalidOperationException>().WithMessage("*RSA*");
    }

    [Fact]
    public async Task HttpIstegi_SahteBaslikaBakmadan_HttpseYonlenir()
    {
        await using var uygulama = await BaslatAsync("yayin");
        using var istemci = uygulama.GetTestClient();
        istemci.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var yanit = await istemci.GetAsync(new Uri("http://ekipzen.test/api/deneme"));

        yanit.StatusCode.Should().Be(HttpStatusCode.PermanentRedirect);
        yanit.Headers.Location.Should().Be(new Uri("https://ekipzen.test/api/deneme"));
    }

    [Fact]
    public async Task ApiYaniti_OnbellegeAlinmaz_VeHstsTasir()
    {
        await using var uygulama = await BaslatAsync("yayin");
        using var istemci = uygulama.GetTestClient();

        var yanit = await istemci.GetAsync(new Uri("https://ekipzen.test/api/deneme"));

        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        yanit.Headers.CacheControl!.NoStore.Should().BeTrue();
        yanit.Headers.Contains("Strict-Transport-Security").Should().BeTrue();
        yanit.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
    }

    public void Dispose() => Directory.Delete(_kok, recursive: true);

    private static IDataProtector Koruyucu(WebApplication uygulama) =>
        uygulama.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");

    private static void SertifikaYaz(string yol, CertificateRequest istek)
    {
        using var sertifika = istek.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(-1));
        File.WriteAllBytes(yol, sertifika.Export(X509ContentType.Pfx, SertifikaParolasi));
    }

    private async Task<WebApplication> BaslatAsync(string yayinKlasoru)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ContentRootPath = Directory.CreateDirectory(Path.Combine(_kok, yayinKlasoru)).FullName,
        });
        builder.Configuration.AddInMemoryCollection(_ayarlar);
        builder.WebHost.UseTestServer();
        builder.AddPersistentKeys();
        builder.AddWebSecurity();

        var uygulama = builder.Build();
        uygulama.UseWebSecurity();
        uygulama.MapGet("/api/deneme", () => "tamam");
        await uygulama.StartAsync();
        return uygulama;
    }
}
