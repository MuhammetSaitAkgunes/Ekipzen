using Ekipzen.Api.Hosting;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Ekipzen.Tests.Unit.Hosting;

public sealed class UretimYapilandirmasiTests
{
    private static readonly string Kok = Path.Combine(Path.GetTempPath(), "ekipzen-uretim");
    private static readonly string Yayin = Path.Combine(Kok, "site");

    private readonly Dictionary<string, string?> _ayarlar = new()
    {
        ["AllowedHosts"] = "ekipzen.test",
        ["App:BaseUrl"] = "https://ekipzen.test",
        ["ConnectionStrings:PlatformConnection"] = "Server=sql.test;Database=Platform;User Id=ekipzen;Password=gizli-deger;Encrypt=True",
        ["Email:Mode"] = "smtp",
        ["DataProtection:KeysPath"] = Path.Combine(Kok, "keys"),
        ["Documents:Path"] = Path.Combine(Kok, "belgeler"),
        ["DataProtection:CertificatePath"] = Path.Combine(Kok, "ekipzen.pfx"),
        ["DataProtection:CertificatePassword"] = "gizli-deger",
        ["Operator:Key"] = "0123456789012345678901234567890123456789",
    };

    [Fact]
    public void TamAyar_KabulEdilir() => Hatalar().Should().BeEmpty();

    /// <summary>Operatör ucu yalnız kurulum yapılırken açılabilir; anahtarsız uygulama yine başlar.</summary>
    [Fact]
    public void OperatorAnahtariYoksa_UygulamaBaslar()
    {
        _ayarlar.Remove("Operator:Key");

        Hatalar().Should().BeEmpty();
    }

    [Fact]
    public void BosAyar_AcilisiDurdurur()
    {
        var dogrula = () => ProductionConfiguration.EnsureValid(new ConfigurationBuilder().Build(), Yayin);

        dogrula.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("AllowedHosts", "*")]
    [InlineData("AllowedHosts", "")]
    [InlineData("App:BaseUrl", "http://ekipzen.test")]
    [InlineData("App:BaseUrl", "https://baska.test")]
    [InlineData("App:BaseUrl", "https://ekipzen.test/yol")]
    [InlineData("App:BaseUrl", "https://kisi:gizli-deger@ekipzen.test")]
    [InlineData("ConnectionStrings:PlatformConnection", "")]
    [InlineData("ConnectionStrings:PlatformConnection", "bozuk")]
    [InlineData("ConnectionStrings:PlatformConnection", "Server=sql.test;Password=gizli-deger")]
    [InlineData("ConnectionStrings:PlatformConnection", "Server=sql.test;Database=P;User Id=e;Password=gizli-deger;Encrypt=False")]
    [InlineData("ConnectionStrings:PlatformConnection", "Server=sql.test;Database=P;User Id=e;Password=gizli-deger;TrustServerCertificate=True")]
    [InlineData("ConnectionStrings:PlatformConnection", "Server=sql.test;Database=P;User Id=sa;Password=gizli-deger")]
    [InlineData("Email:Mode", "outbox")]
    [InlineData("DataProtection:KeysPath", "keys")]
    [InlineData("DataProtection:CertificatePath", null)]
    [InlineData("DataProtection:CertificatePassword", "")]
    [InlineData("Documents:Path", null)]
    [InlineData("Documents:Path", "belgeler")]
    [InlineData("Operator:Key", "gizli-deger")]
    public void GuvensizAyar_DegeriYazilmadanReddedilir(string ad, string? deger)
    {
        _ayarlar[ad] = deger;

        var hatalar = Hatalar();

        hatalar.Should().NotBeEmpty();
        string.Join(' ', hatalar).Should().Contain(ad).And.NotContain("gizli-deger");
    }

    [Theory]
    [InlineData("site", false)]
    [InlineData("site/keys", false)]
    [InlineData("site-keys", true)]
    public void AnahtarKlasoru_YayinKlasorununDisindaOlmali(string klasor, bool kabul)
    {
        _ayarlar["DataProtection:KeysPath"] = Path.Combine(Kok, klasor);

        (Hatalar().Count == 0).Should().Be(kabul);
    }

    private IReadOnlyList<string> Hatalar() => ProductionConfiguration.GetErrors(
        new ConfigurationBuilder().AddInMemoryCollection(_ayarlar).Build(), Yayin);
}
