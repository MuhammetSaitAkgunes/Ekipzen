using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Timesheets;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Puantaj;

public sealed class PuantajFormuTests
{
    private static readonly DateOnly Bugun = new(2026, 12, 28);
    private static readonly DateOnly Gun = new(2026, 11, 5);

    private static readonly TimesheetEntryDetails Eksik = new()
    {
        Kind = TimesheetEntryKind.Absence, StartDate = Gun, EndDate = Gun, Reason = "absent",
    };

    private static readonly TimesheetEntryDetails Mesai = new()
    {
        Kind = TimesheetEntryKind.Overtime, StartDate = Gun, EndDate = Gun, Minutes = 90,
    };

    private static readonly TimesheetEntryDetails Yemek = new()
    {
        Kind = TimesheetEntryKind.MealDays, StartDate = new(2026, 11, 1), EndDate = new(2026, 11, 30), MealDays = 24,
    };

    public static TheoryData<string, TimesheetEntryDetails, string> Hatalilar => new()
    {
        { "tür yok", new TimesheetEntryDetails { StartDate = Gun, EndDate = Gun }, "Kind" },
        { "tanımsız tür", Eksik with { Kind = (TimesheetEntryKind)99, Reason = null }, "Kind" },
        { "neden yok", Eksik with { Reason = null }, "Reason" },
        { "izinden gelen neden elle seçilmez", Eksik with { Reason = "sick" }, "Reason" },
        { "mesaide neden", Mesai with { Reason = "absent" }, "Reason" },
        { "ters tarih", Eksik with { EndDate = Gun.AddDays(-1) }, "EndDate" },
        { "bir yıldan uzun", Eksik with { StartDate = new(2025, 1, 1), EndDate = new(2026, 1, 2) }, "EndDate" },
        { "eksik günde süre", Eksik with { Minutes = 60 }, "Minutes" },
        { "tatilleri bilinmeyen yıl", Eksik with { StartDate = new(2024, 12, 31), EndDate = new(2025, 1, 1) }, "StartDate" },
        { "süre yok", Mesai with { Minutes = null }, "Minutes" },
        { "yirmi dakika", Mesai with { Minutes = 20 }, "Minutes" },
        { "sıfır süre", Mesai with { Minutes = 0 }, "Minutes" },
        { "bir günden uzun", Mesai with { Minutes = 1470 }, "Minutes" },
        { "iki güne yayılan mesai", Mesai with { EndDate = Gun.AddDays(1) }, "EndDate" },
        { "yarınki mesai", Mesai with { StartDate = Bugun.AddDays(1), EndDate = Bugun.AddDays(1) }, "StartDate" },
        { "yemek günü yok", Yemek with { MealDays = null }, "MealDays" },
        { "aydan çok yemek", Yemek with { MealDays = 31 }, "MealDays" },
        { "ayın bir parçası", Yemek with { EndDate = new(2026, 11, 29) }, "EndDate" },
        { "uzun not", Eksik with { Note = new string('a', 501) }, "Note" },
    };

    [Fact]
    public void DogruKayitlar_Gecer()
    {
        foreach (var kayit in new[] { Eksik, Eksik with { EndDate = new(2027, 1, 15) }, Mesai, Mesai with { StartDate = Bugun, EndDate = Bugun }, Yemek, Yemek with { MealDays = 0 } })
        {
            HataliAlanlar(kayit).Should().BeEmpty();
        }
    }

    [Theory]
    [MemberData(nameof(Hatalilar))]
    public void YanlisKayit_YalnizKendiAlaninda_Reddedilir(string neden, TimesheetEntryDetails kayit, string alan) =>
        HataliAlanlar(kayit).Should().Equal([alan], neden);

    private static IEnumerable<string> HataliAlanlar(TimesheetEntryDetails kayit) =>
        new TimesheetEntryDetailsValidator(new SabitSaat(Bugun)).Validate(kayit).Errors.Select(h => h.PropertyName).Distinct();

    private sealed class SabitSaat(DateOnly gun) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(gun, new TimeOnly(9, 0), TimeSpan.Zero);
    }
}
