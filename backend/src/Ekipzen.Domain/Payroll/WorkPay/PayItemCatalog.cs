using Ekipzen.Domain.Payroll.Statutory;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>
/// Hesap kalemleri ve kanundaki değerleri. Puantajın ürettiği her çalışma kalemi buradadır; yeni kalem bir satırdır.
/// Bordro da bu değerleri kullanır, ikinci bir yerde yazılmaz.
/// </summary>
/// <remarks>
/// Metinler 28.12.2026'da okundu. Yer altı işlerinde sınırlar daha yüksektir (fazla çalışmada yüzde yüz, 187,5 saat);
/// Ekipzen bunu bilmez, firma kendi değerini yazar.
/// </remarks>
public static class PayItemCatalog
{
    /// <summary>4857 sayılı Kanun 10.6.2003'te yürürlüğe girdi; bütünüyle geçerli olduğu ilk ay.</summary>
    public static readonly DateOnly FirstMonth = new(2003, 7, 1);

    private const decimal LargestMultiplier = 10m;

    /// <summary>Haftada altı saatin karşılığı; 225 yerine 22 yazılmasını yakalar.</summary>
    private const decimal SmallestMonthlyHours = 30m;

    private static readonly StatutorySource OvertimeRegulation = new(
        "İş Kanununa İlişkin Fazla Çalışma ve Fazla Sürelerle Çalışma Yönetmeliği md. 4",
        new DateOnly(2004, 4, 6),
        "https://csgb.gov.tr/Media/gekgpqcm/iş-kanununa-ilişkin-fazla-çalışma-ve-fazla-sürelerle-çalışma-yönetmeliği.pdf");

    /// <summary>Kararın özeti alomaliye.com'daki aktarımdan okundu.</summary>
    private static readonly StatutorySource RestDayRuling = new(
        "Yargıtay 9. HD, 14.10.2019, E. 2016/7708 K. 2019/18054 (çalışılan hafta tatili bir buçuk yevmiye)",
        new DateOnly(2019, 10, 14),
        "https://www.alomaliye.com/2019/10/14/calisilan-hafta-tatili-ucretinin-hesaplanma-yontemi/");

    private static readonly StatutorySource HourlyWageRuling = new(
        "Yargıtay 9. HD, 27.11.2025, E. 2025/7762 K. 2025/9251 (haftası 45 saat olanda aylık ücret 225'e bölünür)",
        new DateOnly(2025, 11, 27),
        "https://yargi.calismatoplum.org/wp-content/uploads/2026/01/88-13.pdf");

    /// <summary>Ekrandaki sırayla.</summary>
    public static IReadOnlyList<PayItemDefinition> Items { get; } =
    [
        Multiplier(PayItem.Overtime, "Fazla çalışma", PayUnit.HourlyWage, 1.5m, LabourLaw("41"), OvertimeRegulation),
        Multiplier(PayItem.ExtraHours, "Fazla süreli çalışma", PayUnit.HourlyWage, 1.25m, LabourLaw("41"), OvertimeRegulation),
        Multiplier(PayItem.RestDayWork, "Hafta tatilinde çalışma", PayUnit.DailyWage, 1.5m, LabourLaw("46"), RestDayRuling),
        Multiplier(PayItem.HolidayWork, "Resmî tatilde çalışma", PayUnit.DailyWage, 1m, LabourLaw("47")),
        new(PayItem.MonthlyHours, "Aylık çalışma saati", PayUnit.Hours, LegalLimit.AtMost, SmallestMonthlyHours, 744m,
            [new(FirstMonth, 225m, [LabourLaw("63"), HourlyWageRuling])]),
        new(PayItem.DailyMeal, "Günlük yemek tutarı (KDV hariç)", PayUnit.Money, LegalLimit.None, 0m, 100_000m, []),
    ];

    private static readonly Dictionary<PayItem, PayItemDefinition> ByItem = Items.ToDictionary(definition => definition.Item);

    public static PayItemDefinition Of(PayItem item) => ByItem[item];

    private static PayItemDefinition Multiplier(
        PayItem item, string name, PayUnit unit, decimal law, params IReadOnlyList<StatutorySource> sources) =>
        new(item, name, unit, LegalLimit.AtLeast, 0m, LargestMultiplier, [new(FirstMonth, law, sources)]);

    private static StatutorySource LabourLaw(string article) => new(
        $"4857 sayılı İş Kanunu md. {article}",
        new DateOnly(2003, 6, 10),
        "https://www.csgb.gov.tr/Media/crldhi51/4857-say%C4%B1l%C4%B1-i%C5%9F-kanunu.pdf");
}
