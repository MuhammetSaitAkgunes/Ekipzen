using Ekipzen.Infrastructure.Documents;
using Ekipzen.Infrastructure.Retention;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>Kalıcı olarak silinen belgenin satırı durur; onu süzgeç gizler. Süzgeci kaldıran her yer burada yazılıdır.</summary>
public sealed class SilinenBelgeGorunmezTests
{
    private static readonly Type Silinenler =
        typeof(DocumentEraser).Assembly.GetType("Ekipzen.Infrastructure.Retention.ErasedDocuments", throwOnError: true)!;

    [Fact]
    public void SuzgeciYalnizBirYerKaldirir() => TipBasvurulari.EfCagiran("IgnoreQueryFilters").Should().Equal(Silinenler.Name);

    /// <summary>Silen, silineni eksik saymayan ve kimin açtığını söyleyen. Listeye ekleyen, silinen belgeyi kimseye göstermemeli.</summary>
    [Fact]
    public void SilinenleriGorenler_YalnizBunlardir() => TipBasvurulari.Kullanan(Silinenler)
        .Should().BeEquivalentTo(nameof(DocumentEraser), nameof(DocumentGapReader), nameof(DocumentOpeningReader));
}
