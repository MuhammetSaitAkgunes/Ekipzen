using System.Reflection;
using Ekipzen.Infrastructure.Documents;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Belgenin içeriğini yalnız, kimin açtığını yazan yer okur. Dosya veren yeni bir iş <see cref="DocumentOpener"/>'ı
/// kullanmalı; listeyi büyütmek, kaydı atlayan bir yol açmak demektir.
/// </summary>
public sealed class BelgeYalnizKayitlaAcilirTests
{
    [Fact]
    public void DosyaninIceriginiYalnizKaydiYazanOkur() =>
        TipBasvurulari.Cagiran(typeof(DocumentFiles).GetMethod(nameof(DocumentFiles.ReadAsync))!)
            .Should().Equal(nameof(DocumentOpener));

    /// <summary>
    /// İçerik dönen ikinci bir metot yukarıdaki testin gözünden kaçardı. Buraya eklenen metot içerik dönüyorsa ona da
    /// aynı test yazılmalı.
    /// </summary>
    [Fact]
    public void BelgeDosyalarininMetotlari_YalnizBunlardir() =>
        typeof(DocumentFiles)
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(metot => !metot.IsPrivate)
            .Select(metot => metot.Name)
            .Should().BeEquivalentTo(
                nameof(DocumentFiles.WriteAsync), nameof(DocumentFiles.ReadAsync), nameof(DocumentFiles.MatchesAsync), nameof(DocumentFiles.Delete),
                nameof(DocumentFiles.FindExisting));

    /// <summary>Diskteki klasörü ve şifreyi bilen tek sınıf <see cref="DocumentFiles"/> olmalı; başkası dosyaya onsuz ulaşamasın.</summary>
    [Fact]
    public void BelgeKlasorunuYalnizBunlarBilir() =>
        TipBasvurulari.Kullanan(typeof(DocumentStorageFolder))
            .Should().BeEquivalentTo(nameof(DocumentFiles), "DocumentStorage");
}
