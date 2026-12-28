namespace Ekipzen.Domain.Leave;

/// <summary>Olağan çalışma süresinin üst sınırları. Fazlası fazla çalışmadır, düzene yazılmaz.</summary>
/// <remarks>Kaynak: 4857 sayılı İş Kanunu md. 63 (mevzuat.gov.tr, okundu: 28.12.2026). Değişirse tarihli satır olur.</remarks>
public static class WorkTimeRules
{
    public const int WeeklyMinutes = 45 * 60;

    public const int DailyMinutes = 11 * 60;
}
