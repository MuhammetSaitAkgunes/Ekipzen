using Ekipzen.Domain.Leave;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Izin;

public sealed class IzinGunuTests
{
    private static readonly LeaveType Yillik = LeaveCatalog.Find("annual")!;
    private static readonly LeaveType Rapor = LeaveCatalog.Find("sick")!;

    /// <summary>Kabul ölçütü: hafta sonuna ve resmî tatile yayılan izinde yalnız iş günleri sayılır.</summary>
    [Theory]
    [InlineData("2026-10-26", "2026-11-01", DayKind.WeeklyRest, 3.5, "28 Ekim yarım, 29 Ekim tam tatil, cumartesi ve pazar hafta tatili")]
    [InlineData("2026-10-26", "2026-11-01", DayKind.Off, 4.5, "çalışılmayan cumartesi iş günüdür")]
    [InlineData("2026-03-16", "2026-03-24", DayKind.WeeklyRest, 5.5, "ramazan bayramı cuma, cumartesi, pazar; arife perşembe")]
    [InlineData("2026-12-28", "2027-01-04", DayKind.WeeklyRest, 5, "yılbaşı cuma")]
    [InlineData("2026-06-15", "2026-06-15", DayKind.Off, 1, "tek gün")]
    [InlineData("2026-06-20", "2026-06-21", DayKind.WeeklyRest, 0, "yalnız hafta sonu")]
    [InlineData("2026-10-29", "2026-10-29", DayKind.Off, 0, "yalnız tatil")]
    public void YillikIzin_HaftaTatiliVeResmiTatilDusulerekSayilir(
        string ilk, string son, DayKind cumartesi, double beklenen, string neden)
    {
        var gunler = Gunler(Duzen("2020-01-01", cumartesi));

        gunler.Count(Yillik, Tarih(ilk), Tarih(son)).Should().Be((decimal)beklenen, neden);
    }

    [Fact]
    public void OtekiTurler_TakvimGunudur_DuzenGerekmez()
    {
        Gunler().Count(Rapor, Tarih("2026-10-26"), Tarih("2026-11-01")).Should().Be(7);
        Gunler().Count(Rapor, Tarih("2032-01-01"), Tarih("2032-01-02")).Should().Be(2);
    }

    [Fact]
    public void DuzenDegisirse_HerGunKendiDuzeniyleSayilir()
    {
        var gunler = Gunler(Duzen("2026-06-15", DayKind.WeeklyRest), Duzen("2020-01-01", DayKind.Work));

        gunler.Count(Yillik, Tarih("2026-06-13"), Tarih("2026-06-13")).Should().Be(1, "o cumartesi çalışılıyordu");
        gunler.Count(Yillik, Tarih("2026-06-13"), Tarih("2026-06-20")).Should().Be(6);
    }

    /// <summary>Kişinin düzeni başladığı günden sonra geçerlidir; firmanın sonradan değişmesi onu etkilemez.</summary>
    [Fact]
    public void KisininKendiDuzeni_FirmaninkininYerineGecer()
    {
        var gunler = Gunler(
            Duzen("2020-01-01", DayKind.WeeklyRest), Duzen("2026-07-01", DayKind.WeeklyRest),
            Duzen("2026-06-15", DayKind.Work, personel: 7), Duzen("2020-01-01", DayKind.Work, personel: 8));

        gunler.Count(Yillik, Tarih("2026-06-13"), Tarih("2026-06-13")).Should().Be(0, "kendi düzeni başlamamıştı");
        gunler.Count(Yillik, Tarih("2026-06-20"), Tarih("2026-06-20")).Should().Be(1);
        gunler.Count(Yillik, Tarih("2026-07-04"), Tarih("2026-07-04")).Should().Be(1);
    }

    [Fact]
    public void EksikBilgi_SessizceSayilmaz()
    {
        var gunler = Gunler(Duzen("2026-01-01", DayKind.Off));

        gunler.FindGap(Yillik, Tarih("2025-12-31"), Tarih("2026-01-05")).Should().Be(LeaveDaysGap.WorkPattern);
        gunler.FindGap(Yillik, Tarih("2031-12-31"), Tarih("2032-01-05")).Should().Be(LeaveDaysGap.HolidayCalendar);
        gunler.Count(Yillik, Tarih("2025-12-31"), Tarih("2026-01-05")).Should().BeNull();
        gunler.FindGap(Yillik, Tarih("2026-01-01"), Tarih("2026-01-05")).Should().BeNull();
    }

    /// <summary>7578 sayılı Kanun 1 Mayıs 2026'da yürürlüğe girdi; önceki izin eski süreyle değerlendirilir.</summary>
    [Theory]
    [InlineData("paternity", 5, 10)]
    [InlineData("maternity", 112, 168)]
    [InlineData("foster_care", null, 10)]
    [InlineData("marriage", 3, 3)]
    [InlineData("annual", null, null)]
    public void KanundakiSure_BaslangicGununeGoreDegisir(string tur, int? once, int? sonra)
    {
        LeaveCatalog.Find(tur)!.LimitOn(Tarih("2026-04-30")).Should().Be(once);
        LeaveCatalog.Find(tur)!.LimitOn(Tarih("2026-05-01")).Should().Be(sonra);
    }

    private static LeaveDays Gunler(params WorkPattern[] duzenler) => new(new WorkSchedule(duzenler, employeeId: 7));

    private static DateOnly Tarih(string gun) => DateOnly.Parse(gun, System.Globalization.CultureInfo.InvariantCulture);

    private static WorkPattern Duzen(string gecerlilik, DayKind cumartesi, int? personel = null)
    {
        var duzen = new WorkPattern { EmployeeId = personel, EffectiveFrom = Tarih(gecerlilik), CreatedAtUtc = default, CreatedByUserId = "deneme" };
        foreach (var gun in Enum.GetValues<DayOfWeek>())
        {
            var tur = gun switch
            {
                DayOfWeek.Sunday => DayKind.WeeklyRest,
                DayOfWeek.Saturday => cumartesi,
                _ => DayKind.Work,
            };
            duzen.SetDay(gun, tur, tur == DayKind.Work ? 450 : 0);
        }

        return duzen;
    }
}
