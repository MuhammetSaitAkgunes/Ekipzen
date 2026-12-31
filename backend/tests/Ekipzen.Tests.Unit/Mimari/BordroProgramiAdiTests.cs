using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.PayrollFiles;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Ekipzen hiçbir bordro programına bağlı değildir: bir programın adı yalnız kendi çevirici klasöründe geçer. Tablo, kod,
/// uç, ekran ya da açıklama satırı bir programın adını taşıyorsa çekirdek onu tanımaya başlamıştır.
/// </summary>
public sealed class BordroProgramiAdiTests
{
    private const string CeviricilerinYeri = "backend/src/Ekipzen.Infrastructure/PayrollFiles/";

    private static readonly string[] Programlar = ["Luca", "Logo Bordro", "Zirve", "Mikro", "Netsis", "Eta Bordro", "Orka", "Datasoft"];

    [Fact]
    public void ProgramAdi_YalnizCeviricisininKlasorundeGecer()
    {
        var kok = DepoKoku();
        var dosyalar = new[] { "backend/src", "frontend/src" }
            .SelectMany(klasor => Directory.EnumerateFiles(Path.Combine(kok, klasor), "*", SearchOption.AllDirectories))
            .Select(yol => (Yol: Path.GetRelativePath(kok, yol).Replace('\\', '/'), Tam: yol))
            .Where(dosya => dosya.Yol.EndsWith(".cs", StringComparison.Ordinal) || dosya.Yol.EndsWith(".ts", StringComparison.Ordinal)
                || dosya.Yol.EndsWith(".tsx", StringComparison.Ordinal))
            .Where(dosya => !dosya.Yol.Contains("/obj/", StringComparison.Ordinal))
            .ToList();
        dosyalar.Should().HaveCountGreaterThan(300, "denemenin anlamı kaynağın gerçekten okunmasına bağlı");

        var gecenler =
            from dosya in dosyalar
            let metin = File.ReadAllText(dosya.Tam) + dosya.Yol
            from program in Programlar
            where !dosya.Yol.StartsWith($"{CeviricilerinYeri}{program.Replace(" ", string.Empty)}/", StringComparison.Ordinal)
            where metin.Contains(program, StringComparison.OrdinalIgnoreCase)
            select $"{program}: {dosya.Yol}";

        gecenler.Should().BeEmpty("program adı yalnız kendi çeviricisinde geçer");
    }

    /// <summary>Çeviriciyi kimse adıyla çağırmaz; uygulama hepsini arayüzünden bulur.</summary>
    [Fact]
    public void Ceviriciler_AdiylaKullanilmaz() =>
        EkipzenDerlemeleri.Hepsi.SelectMany(derleme => derleme.GetTypes())
            .Where(tip => tip.IsClass && (tip.IsAssignableTo(typeof(IPayrollFileFormat)) || tip.IsAssignableTo(typeof(IExternalStatementFormat))))
            .SelectMany(TipBasvurulari.Kullanan)
            .Should().BeEmpty();

    private static string DepoKoku()
    {
        for (var dizin = new DirectoryInfo(AppContext.BaseDirectory); dizin is not null; dizin = dizin.Parent)
        {
            if (Directory.Exists(Path.Combine(dizin.FullName, "backend", "src")))
            {
                return dizin.FullName;
            }
        }

        throw new DirectoryNotFoundException("Deponun kökü test çıktısının üst dizinlerinde bulunamadı.");
    }
}
