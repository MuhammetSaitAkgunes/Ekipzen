namespace Ekipzen.Domain.Timesheets;

/// <param name="Date">Sorunun ilk günü; bütün ayı ilgilendiriyorsa boş.</param>
/// <param name="EntryId">Sorunlu puantaj kaydı.</param>
public sealed record TimesheetIssue(TimesheetIssueKind Kind, DateOnly? Date = null, int? EntryId = null)
{
    /// <summary>Bu düzelmeden ay kesinleşmiş sayılamaz. Ötekiler yalnız uyarıdır.</summary>
    public bool IsUnclear => Kind is not (
        TimesheetIssueKind.PartTimePremiumDays or TimesheetIssueKind.MealDaysExceedWorkedDays
        or TimesheetIssueKind.DailyLimitExceeded or TimesheetIssueKind.ExtraHoursAboveWeeklyLimit
        or TimesheetIssueKind.OvertimeOnRestDay or TimesheetIssueKind.YearlyOvertimeExceeded);
}

public enum TimesheetIssueKind
{
    /// <summary>Bu günler için çalışma düzeni girilmemiş.</summary>
    WorkPatternMissing,

    /// <summary>Karar bekleyen izin var.</summary>
    LeavePending,

    LeaveUnreadable,

    EntryUnreadable,

    /// <summary>Aynı güne hem izin hem puantaj kaydı düşüyor. İzin sayılır, kayıt sayılmaz.</summary>
    EntryOverlapsLeave,

    /// <summary>Kaydın günü çalışma döneminin dışında kalmış.</summary>
    EntryOutsideEmployment,

    /// <summary>Hafta tatili ya da resmî tatil çalışması yazılan gün artık öyle bir gün değil.</summary>
    WorkDoesNotFitDay,

    /// <summary>
    /// Kişi ay içinde çıkıp yeniden girmiş; ayın tamamına yazılan yemek gününün hangi döneme ait olduğu bilinmez.
    /// </summary>
    MealDaysInTwoPeriods,

    /// <summary>Kısmi süreli çalışanın prim günü saatinden bulunur, burada hesaplanmaz.</summary>
    PartTimePremiumDays,

    MealDaysExceedWorkedDays,

    /// <summary>Günlük çalışma 11 saati aşıyor.</summary>
    DailyLimitExceeded,

    /// <summary>Haftalık düzenle birlikte 45 saati aşan süre, fazla süreli çalışma yazılmış.</summary>
    ExtraHoursAboveWeeklyLimit,

    /// <summary>
    /// Hafta tatili ya da resmî tatil gününe fazla çalışma yazılmış, tatil çalışması yazılmamış. Tatil çalışmasını aşan
    /// kısım gerçekten fazla çalışma olabildiği için engellenmez.
    /// </summary>
    OvertimeOnRestDay,

    /// <summary>Yıl başından ay sonuna fazla çalışma 270 saati aşıyor.</summary>
    YearlyOvertimeExceeded,
}
