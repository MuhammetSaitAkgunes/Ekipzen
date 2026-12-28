namespace Ekipzen.Domain.Timesheets;

/// <summary>Ayın gününden prim gününe geçiş ve fazla çalışmanın sınırları.</summary>
public static class TimesheetRules
{
    /// <remarks>
    /// 4857 md. 41 (csgb.gov.tr'deki metin) ve Fazla Çalışma Yönetmeliği md. 5; okundu: 28.12.2026. Değişirse tarihli satır olur.
    /// </remarks>
    public const int YearlyOvertimeMinutes = 270 * 60;

    /// <summary>Yarım saatten kısa süre yarım saat, yarım saati aşan bir saat sayılır; kayıt bu adımla yazılır.</summary>
    /// <remarks>Fazla Çalışma Yönetmeliği md. 5 (csgb.gov.tr, okundu: 28.12.2026).</remarks>
    public const int StepMinutes = 30;

    private const int FullMonth = 30;

    /// <summary>
    /// Ay tamsa kaç gün çektiğine bakılmadan 30. Eksik gün varsa ya da ay içinde girilip çıkılmışsa ayın kendi gün
    /// sayısından düşülür: 31 günlük ayda bir eksik gün 30, 28 günlük ayda 27 eder.
    /// </summary>
    /// <remarks>
    /// SGK 2020/20 sayılı Genelge, prim ödeme gün sayısı bölümü. Genelgenin kendisi açılamadı, örnekleri
    /// alomaliye.com'daki aktarımdan okundu (28.12.2026).
    /// </remarks>
    /// <param name="daysInMonth">Ayın gün sayısı.</param>
    /// <param name="paidDays">Çalışma döneminin içinde kalan ve ücreti ödenen günler, tatiller dahil.</param>
    public static int PremiumDays(int daysInMonth, int paidDays) =>
        paidDays == daysInMonth ? FullMonth : Math.Min(paidDays, FullMonth);
}
