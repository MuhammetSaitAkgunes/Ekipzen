using System.Xml.Linq;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Üçüncü taraf paketler ücretsiz sürümlerinde kalır (AGENTS.md, Teknik sabitler).
/// MediatR 13 ve FluentAssertions 8 ticari lisansa geçti; bu test, merkezi paket dosyasında
/// bu sürümlere izin veren bir tanım kalmasını engeller.
/// </summary>
public sealed class PaketLisansTavaniTests
{
    private static readonly string[] YasakliPaketler = ["QuestPDF", "Mapster", "AutoMapper", "MassTransit"];

    [Theory]
    [InlineData("MediatR", 13)]
    [InlineData("FluentAssertions", 8)]
    public void LisansliPaket_YasakliMajorSurumeIzinVermez(string paket, int yasakMajor)
    {
        var surumler = MerkeziPaketSurumleri();

        surumler.Should().ContainKey(paket);
        TavaniAsmaz(surumler[paket], yasakMajor).Should().BeTrue(
            $"{paket} için '{surumler[paket]}' ifadesi {yasakMajor}.x sürümüne izin vermemeli");
    }

    [Fact]
    public void YasakliPaket_MerkeziListedeYok()
    {
        MerkeziPaketSurumleri().Keys.Should().NotContain(YasakliPaketler);
    }

    /// <summary>Kuralın kendisinin doğru yorumladığını sabitleyen örnekler.</summary>
    [Theory]
    [InlineData("[12.4.1,13.0.0)", 13, true)]   // üst sınır 13.0.0 hariç
    [InlineData("[12.4.1]", 13, true)]          // tam sürüm
    [InlineData("[12.4.1,13.0.0]", 13, false)]  // 13.0.0 dahil
    [InlineData("[12.4.1,14.0.0)", 13, false)]  // 13.x'e izin veriyor
    [InlineData("12.4.1", 13, false)]           // NuGet'te yalın sürüm "en az" demektir, üstü açık
    [InlineData("[12.4.1,)", 13, false)]        // üstü açık aralık
    [InlineData("13.0.0", 13, false)]
    public void TavaniAsmaz_NuGetSurumIfadesiniDogruYorumlar(string ifade, int yasakMajor, bool beklenen)
    {
        TavaniAsmaz(ifade, yasakMajor).Should().Be(beklenen);
    }

    /// <summary>
    /// <paramref name="surumIfadesi"/> (NuGet sürüm ya da aralık ifadesi) <paramref name="yasakMajor"/>
    /// veya üzerindeki hiçbir sürümün çözülmesine izin vermiyorsa <c>true</c> döner.
    /// </summary>
    internal static bool TavaniAsmaz(string surumIfadesi, int yasakMajor)
    {
        var ifade = surumIfadesi.Trim();

        // Yalın sürüm ("12.4.1") NuGet'te "en az 12.4.1" demektir: üst sınırı yoktur.
        if (!ifade.StartsWith('[') && !ifade.StartsWith('('))
        {
            return false;
        }

        var kapanis = ifade[^1];
        var sinirlar = ifade[1..^1].Split(',');

        // Virgülsüz aralık ("[12.4.1]") tam sürümdür; üst sınır alt sınırın kendisidir.
        var ustSinir = (sinirlar.Length == 1 ? sinirlar[0] : sinirlar[1]).Trim();

        // Boş üst sınır ("[12.4.1,)") ya da tanınmayan biçim: emin değilsek tavanı korumuyor say.
        if (!Version.TryParse(ustSinir, out var ust))
        {
            return false;
        }

        // ')' üst sınırı hariç tutar: en fazla tam olarak X.0.0'a kadar yazılabilir.
        // ']' dahil eder: üst sınırın kendisi de yasak major'ün altında kalmalı.
        return kapanis == ')'
            ? ust <= new Version(yasakMajor, 0, 0)
            : ust.Major < yasakMajor;
    }

    private static Dictionary<string, string> MerkeziPaketSurumleri()
    {
        var dosya = PaketDosyasiniBul();
        return XDocument.Load(dosya)
            .Descendants("PackageVersion")
            .ToDictionary(
                eleman => (string)eleman.Attribute("Include")!,
                eleman => (string)eleman.Attribute("Version")!);
    }

    private static string PaketDosyasiniBul()
    {
        for (var dizin = new DirectoryInfo(AppContext.BaseDirectory); dizin is not null; dizin = dizin.Parent)
        {
            var aday = Path.Combine(dizin.FullName, "Directory.Packages.props");
            if (File.Exists(aday))
            {
                return aday;
            }
        }

        throw new FileNotFoundException("Directory.Packages.props test çıktısının üst dizinlerinde bulunamadı.");
    }
}
