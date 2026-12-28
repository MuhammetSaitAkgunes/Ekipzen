using Ekipzen.Domain.Leave;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Izin;

/// <summary>Beklenen günler Diyanet'in yıllık resmî tatil listelerinden elle alındı, koddan değil.</summary>
public sealed class ResmiTatilTests
{
    [Theory]
    [InlineData(2025, "29.03 yarım, 30.03, 31.03, 01.04", "05.06 yarım, 06.06, 07.06, 08.06, 09.06")]
    [InlineData(2026, "19.03 yarım, 20.03, 21.03, 22.03", "26.05 yarım, 27.05, 28.05, 29.05, 30.05")]
    [InlineData(2027, "08.03 yarım, 09.03, 10.03, 11.03", "15.05 yarım, 16.05, 17.05, 18.05, 19.05")]
    [InlineData(2028, "25.02 yarım, 26.02, 27.02, 28.02", "04.05 yarım, 05.05, 06.05, 07.05, 08.05")]
    [InlineData(2029, "13.02 yarım, 14.02, 15.02, 16.02", "23.04, 24.04, 25.04, 26.04, 27.04")]
    [InlineData(2030, "03.02 yarım, 04.02, 05.02, 06.02", "12.04 yarım, 13.04, 14.04, 15.04, 16.04")]
    [InlineData(2031, "23.01 yarım, 24.01, 25.01, 26.01", "01.04 yarım, 02.04, 03.04, 04.04, 05.04")]
    public void DiniBayramlar_ArifesiYarimGunle(int yil, string ramazan, string kurban)
    {
        GunleriYaz(yil, "Ramazan").Should().Be(ramazan);
        GunleriYaz(yil, "Kurban").Should().Be(kurban);
    }

    [Fact]
    public void UlusalGunler_HerYilAyniTarihte_28EkimYarimGun()
    {
        var tatiller = HolidayCalendar.OfYear(2028);

        tatiller.Where(t => !t.Name.Contains("Ramazan") && !t.Name.Contains("Kurban")).Select(Yaz).Should().Equal(
            "01.01", "23.04", "01.05", "19.05", "15.07", "30.08", "28.10 yarım", "29.10");
        tatiller.Should().BeInAscendingOrder(t => t.Date);
    }

    /// <summary>19 Mayıs 2027 hem gençlik bayramı hem kurbanın son günü; 23 Nisan 2029 hem tam tatil hem arife.</summary>
    [Fact]
    public void AyniGuneRastlayanTatiller_TekSatirdir_TamGunYarimaInmez()
    {
        var mayis = HolidayCalendar.Find(new DateOnly(2027, 5, 19))!;
        mayis.Name.Should().Contain("Gençlik").And.Contain("Kurban");
        mayis.IsHalfDay.Should().BeFalse();

        HolidayCalendar.Find(new DateOnly(2029, 4, 23))!.IsHalfDay.Should().BeFalse();
        HolidayCalendar.OfYear(2027).Select(t => t.Date).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Kapsam_BilinmeyenYiliTatilsizSaymaz()
    {
        HolidayCalendar.Covers(new DateOnly(2025, 1, 1), new DateOnly(2031, 12, 31)).Should().BeTrue();
        HolidayCalendar.Covers(new DateOnly(2024, 12, 31), new DateOnly(2025, 1, 2)).Should().BeFalse();
        HolidayCalendar.Covers(new DateOnly(2031, 12, 31), new DateOnly(2032, 1, 1)).Should().BeFalse();
        HolidayCalendar.OfYear(2032).Should().BeEmpty();
    }

    private static string GunleriYaz(int yil, string ad) =>
        string.Join(", ", HolidayCalendar.OfYear(yil).Where(t => t.Name.Contains(ad)).Select(Yaz));

    private static string Yaz(PublicHoliday tatil) => $"{tatil.Date:dd.MM}{(tatil.IsHalfDay ? " yarım" : string.Empty)}";
}
