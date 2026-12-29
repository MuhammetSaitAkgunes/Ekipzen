using Ekipzen.Domain.Reminders;
using Ekipzen.Domain.Timesheets;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Hatirlatma;

public sealed class BeklenenAylarTests
{
    private static readonly TimesheetMonth Kasim = new(2026, 11);

    [Fact]
    public void HicKapanisYoksa_YalnizBitenSonAyBeklenir() =>
        AwaitedMonths.Find(Kasim, earliest: null, _ => true).Should().Equal(Kasim.First);

    [Fact]
    public void IlkKapanistanSonrakiBosluklar_Beklenir_OncesiBeklenmez()
    {
        DateOnly[] kapali = [new(2026, 7, 1), new(2026, 9, 1)];

        AwaitedMonths.Find(Kasim, kapali[0], ay => !kapali.Contains(ay.First))
            .Should().Equal(new DateOnly(2026, 8, 1), new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1));
    }

    [Fact]
    public void IsiTamamlananYaDaYapilamayanAy_Beklenmez() =>
        AwaitedMonths.Find(Kasim, new DateOnly(2025, 12, 1), _ => false).Should().BeEmpty();

    /// <summary>Saat geriye alınmış bir sunucuda sonsuz ya da ters bir liste çıkmasın.</summary>
    [Fact]
    public void IlkAySonAydanSonraysa_YalnizSonAyaBakilir() =>
        AwaitedMonths.Find(Kasim, new DateOnly(2027, 3, 1), _ => true).Should().Equal(Kasim.First);
}
