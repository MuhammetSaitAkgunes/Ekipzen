using Ekipzen.Domain.Documents;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Belge;

/// <summary>Tek türün kuralı <see cref="ZorunluBelgelerTests"/> içinde dokuz halde denenir; burada karışık tür farkı.</summary>
public sealed class BelgeYenilemeTests
{
    private static readonly DateOnly Tarih = new(2027, 1, 15);

    [Theory]
    [InlineData("other", new[] { 1, 2 })]
    [InlineData("other_health", new[] { 1, 2 })]
    [InlineData("health_report", new[] { 2 })]
    [InlineData("bilinmeyen", new[] { 2 })]
    public void KarisikTurde_TarihiOlanHerBelgeIzlenir(string tur, int[] izlenenler) =>
        DocumentRenewal.Watched(tur, [new(1, tur, Tarih), new(2, tur, Tarih.AddYears(1))])
            .Select(d => d.Id).Should().BeEquivalentTo(izlenenler);

    [Fact]
    public void TarihsizBelge_KarisikTurdeOtekiniOrtmez_Izlenmez() =>
        DocumentRenewal.Watched("other", [new(1, "other", Tarih), new(2, "other", null)])
            .Should().ContainSingle().Which.Id.Should().Be(1);
}
