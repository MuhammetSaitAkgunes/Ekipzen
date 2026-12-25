using Ekipzen.Domain.Documents;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Belge;

public sealed class SureTakvimiTests
{
    private static readonly DateOnly Bugun = new(2026, 12, 25);

    /// <summary>Son tarihte belge hâlâ geçerlidir; süresi ertesi gün geçer.</summary>
    [Theory]
    [InlineData(30, 30)]
    [InlineData(8, 30)]
    [InlineData(7, 7)]
    [InlineData(0, 7)]
    [InlineData(-1, -1)]
    [InlineData(-400, -1)]
    public void KalanGun_BasamagaDuser(int kalan, int basamak) =>
        ExpirySchedule.StageOn(Bugun.AddDays(kalan), Bugun).Should().Be(basamak);

    [Fact]
    public void Liste_IlkBildirimleAyniGunBaslar() => ExpirySchedule.WarningDays.Should().Be(30);
}
