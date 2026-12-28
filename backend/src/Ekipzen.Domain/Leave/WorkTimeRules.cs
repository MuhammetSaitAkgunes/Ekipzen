namespace Ekipzen.Domain.Leave;

/// <summary>Olağan çalışma süresinin üst sınırları. Fazlası fazla çalışmadır, düzene yazılmaz.</summary>
/// <remarks>Kaynak: 4857 sayılı İş Kanunu md. 63 (mevzuat.gov.tr, okundu: 28.12.2026). Değişirse tarihli satır olur.</remarks>
public static class WorkTimeRules
{
    public const int WeeklyMinutes = 45 * 60;

    public const int DailyMinutes = 11 * 60;

    /// <summary>Haftalık 45 saatin altı iş gününe düşen payı; tatil gününün ücreti de bu süreye göredir (md. 49).</summary>
    public const int NormalDayMinutes = WeeklyMinutes / WorkDaysInWeek;

    private const int WorkDaysInWeek = 6;

    private const int DaysInMonth = 30;

    /// <summary>Haftalık süreye denk gelen aylık saat: 45 saatte 225, 37,5 saatte 187,5.</summary>
    /// <remarks>Yargıtay 9. HD, 27.11.2025, E. 2025/7762 K. 2025/9251 (yargi.calismatoplum.org, okundu: 28.12.2026).</remarks>
    public static decimal MonthlyHours(int weeklyMinutes) => weeklyMinutes / 60m / WorkDaysInWeek * DaysInMonth;
}
