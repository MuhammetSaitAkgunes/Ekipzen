using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Infrastructure.PayrollFiles;

/// <summary>Eksik gün nedenlerinin SGK'daki numaraları.</summary>
/// <remarks>
/// Kaynak: SGK, Sigortalı İşten Ayrılış Bildirgesi açıklamaları (sgk.gov.tr, okundu: 28.12.2026). "Diğer" bilerek yoktur:
/// orada 14, ikincil kaynakların güncel listelerinde 13'tür. Belirsiz kod yazılmaz, kişi programda seçer.
/// </remarks>
internal static class MissingReasonCodes
{
    private const string Several = "12";

    private static readonly Dictionary<string, string> Numbers = new(StringComparer.Ordinal)
    {
        ["sick"] = "01",
        ["discipline"] = "03",
        ["custody"] = "04",
        ["detention"] = "05",
        ["time_records"] = "07",
        ["strike"] = "08",
        ["lockout"] = "09",
        ["public_events"] = "10",
        ["natural_disaster"] = "11",
        ["absent"] = "15",
        ["termination_day"] = "16",
        ["short_time_work"] = "18",
        ["unpaid_maternity"] = "19",
        ["unpaid_travel"] = "20",
        ["other_unpaid_leave"] = "21",
    };

    /// <summary>Ayın bildirilecek nedeni. Eksik gün yoksa ya da kodu bilinmiyorsa boş.</summary>
    /// <remarks>31 günlük ayda bir gün eksik olsa da prim günü 30'dur; tam bildirilen ayda neden yazılmaz.</remarks>
    public static string? Of(TimesheetTotals totals) => totals switch
    {
        { MissingDays: 0 } or { PremiumDays: 30 } => null,
        { MissingByReason.Count: > 1 } => Several,
        { MissingByReason: [{ Reason: { } reason }] } => Numbers.GetValueOrDefault(reason.Code),
        _ => null,
    };

    /// <summary>Eksik gün bildirilecek ama kodu yazılamıyor.</summary>
    public static bool IsUnknown(TimesheetTotals totals) =>
        totals is { MissingDays: > 0, PremiumDays: not 30 } && Of(totals) is null;
}
