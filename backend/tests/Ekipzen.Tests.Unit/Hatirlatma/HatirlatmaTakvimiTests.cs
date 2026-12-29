using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Reminders;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Hatirlatma;

public sealed class HatirlatmaTakvimiTests
{
    private static readonly DateOnly Bugun = new(2026, 12, 29);

    [Theory]
    [InlineData(null, false, true)]
    [InlineData(0, false, false)]
    [InlineData(6, false, false)]
    [InlineData(7, false, true)]
    [InlineData(40, false, true)]
    [InlineData(1, true, true)]
    public void IlkGun_VeHaftadaBirGider_YeniIsHaftayiBeklemez(int? gunOnce, bool yeniIs, bool gider) =>
        ReminderSchedule.IsDue(gunOnce is { } gun ? Bugun.AddDays(-gun) : null, Bugun, yeniIs).Should().Be(gider);

    /// <summary>Müşavirin belge özeti haftada bir çıkar. Bir basamak haftadan kısa sürseydi özet onu görmeden geçebilirdi.</summary>
    [Fact]
    public void BelgeninHerBasamagi_EnAzBirHaftaSurer() =>
        ExpirySchedule.Stages.Zip(ExpirySchedule.Stages.Skip(1), (bir, sonraki) => bir - sonraki)
            .Should().OnlyContain(gun => gun >= ReminderSchedule.RepeatDays);
}
