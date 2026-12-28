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

    /// <summary>Diskteki klasörü ve şifreyi bilen tek sınıf <see cref="DocumentFiles"/> olmalı; başkası dosyaya onsuz ulaşamasın.</summary>
    [Fact]
    public void BelgeKlasorunuYalnizBunlarBilir() =>
        TipBasvurulari.Kullanan(typeof(DocumentStorageFolder))
            .Should().BeEquivalentTo(nameof(DocumentFiles), "DocumentStorage");
}
