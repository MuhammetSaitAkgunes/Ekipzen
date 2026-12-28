namespace Ekipzen.Domain.Leave;

/// <summary>
/// Ulusal bayram ve genel tatil günleri. Yeni yıl eklemek yalnız <see cref="ReligiousHolidays"/> listesine bir satırdır.
/// </summary>
/// <remarks>
/// Günler ve yarım günler: 2429 sayılı Kanun md. 1 ve 2 (mevzuat.gov.tr, okundu: 28.12.2026). Dini bayramların
/// tarihleri: Diyanet İşleri Başkanlığı'nın yıllık resmî tatil listeleri (vakithesaplama.diyanet.gov.tr,
/// okundu: 28.12.2026). Kanunun cuma biten tatili cumartesiye uzatan hükmü kamu daireleri içindir, burada uygulanmaz.
/// </remarks>
public static class HolidayCalendar
{
    /// <summary>Bayramların ilk günleri. Arife bir önceki gündür.</summary>
    private static readonly Dictionary<int, (DateOnly Ramadan, DateOnly Sacrifice)> ReligiousHolidays = new()
    {
        [2025] = (new(2025, 3, 30), new(2025, 6, 6)),
        [2026] = (new(2026, 3, 20), new(2026, 5, 27)),
        [2027] = (new(2027, 3, 9), new(2027, 5, 16)),
        [2028] = (new(2028, 2, 26), new(2028, 5, 5)),
        [2029] = (new(2029, 2, 14), new(2029, 4, 24)),
        [2030] = (new(2030, 2, 4), new(2030, 4, 13)),
        [2031] = (new(2031, 1, 24), new(2031, 4, 2)),
    };

    private static readonly Dictionary<DateOnly, PublicHoliday> ByDate =
        ReligiousHolidays.Keys.SelectMany(BuildYear).ToDictionary(h => h.Date);

    public static int FirstYear { get; } = ReligiousHolidays.Keys.Min();

    public static int LastYear { get; } = ReligiousHolidays.Keys.Max();

    /// <summary>Aralığın bütün yılları takvimde var mı? Yoksa o yılın tatili "yok" sanılmamalı.</summary>
    public static bool Covers(DateOnly from, DateOnly to) => from.Year >= FirstYear && to.Year <= LastYear;

    public static PublicHoliday? Find(DateOnly date) => ByDate.GetValueOrDefault(date);

    /// <summary>Yılın tatilleri tarih sırasıyla; yıl takvimde yoksa boş.</summary>
    public static IReadOnlyList<PublicHoliday> OfYear(int year) =>
        [.. ByDate.Values.Where(h => h.Date.Year == year).OrderBy(h => h.Date)];

    private static IEnumerable<PublicHoliday> BuildYear(int year)
    {
        var (ramadan, sacrifice) = ReligiousHolidays[year];
        return NationalHolidays(year)
            .Concat(Religious("Ramazan Bayramı", ramadan, days: 3))
            .Concat(Religious("Kurban Bayramı", sacrifice, days: 4))
            .GroupBy(h => h.Date)
            .Select(Merge);
    }

    private static IEnumerable<PublicHoliday> NationalHolidays(int year) =>
    [
        new(new(year, 1, 1), "Yılbaşı", false),
        new(new(year, 4, 23), "Ulusal Egemenlik ve Çocuk Bayramı", false),
        new(new(year, 5, 1), "Emek ve Dayanışma Günü", false),
        new(new(year, 5, 19), "Atatürk'ü Anma, Gençlik ve Spor Bayramı", false),
        new(new(year, 7, 15), "Demokrasi ve Millî Birlik Günü", false),
        new(new(year, 8, 30), "Zafer Bayramı", false),
        new(new(year, 10, 28), "Cumhuriyet Bayramı arifesi", true),
        new(new(year, 10, 29), "Cumhuriyet Bayramı", false),
    ];

    private static IEnumerable<PublicHoliday> Religious(string name, DateOnly first, int days) =>
        Enumerable.Range(0, days)
            .Select(i => new PublicHoliday(first.AddDays(i), $"{name} {i + 1}. gün", false))
            .Prepend(new PublicHoliday(first.AddDays(-1), $"{name} arifesi", true));

    /// <summary>Tam gün tatile rastlayan arife o günü yarıma indirmez.</summary>
    private static PublicHoliday Merge(IGrouping<DateOnly, PublicHoliday> sameDay) => new(
        sameDay.Key, string.Join(", ", sameDay.Select(h => h.Name)), sameDay.All(h => h.IsHalfDay));
}
