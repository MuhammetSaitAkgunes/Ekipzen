namespace Ekipzen.Domain.Timesheets;

/// <summary>Bir personelin bir aylık toplamları. Ay sonu kapanışı ve bordro bunu okur.</summary>
/// <remarks>Gün sayıları takvim günüdür; <see cref="WorkedDays"/> dışındakiler birbirini dışlar.</remarks>
public sealed record TimesheetTotals
{
    /// <summary>SGK'ya bildirilecek gün, 0-30. Güvenle bulunamıyorsa boş.</summary>
    public required int? PremiumDays { get; init; }

    /// <summary>Fiilen çalışılan gün; prim gününden ayrıdır. Düzeni bilinmeyen gün varsa boş.</summary>
    public required int? WorkedDays { get; init; }

    /// <summary>Yazıldıysa yazılan, yoksa çalışılan gün.</summary>
    public required int? MealDays { get; init; }

    public required bool MealDaysEntered { get; init; }

    public required int WeeklyRestDays { get; init; }

    public required int OffDays { get; init; }

    public required int HolidayDays { get; init; }

    /// <summary>İzinli geçen takvim günü. Arife de bir gündür; bakiyeden düşen gün izin kaydındadır.</summary>
    public required int AnnualLeaveDays { get; init; }

    public required int OtherPaidLeaveDays { get; init; }

    public required int MissingDays { get; init; }

    /// <summary>Eksik günlerin nedenlere dağılımı. Birden çok satır, birden çok neden demektir.</summary>
    public required IReadOnlyList<MissingDaysByReason> MissingByReason { get; init; }

    public required int OvertimeMinutes { get; init; }

    public required int ExtraHoursMinutes { get; init; }

    public required int RestDayWorkDays { get; init; }

    public required int RestDayWorkMinutes { get; init; }

    public required int HolidayWorkDays { get; init; }

    /// <summary><see cref="HolidayWorkDays"/> içinden arifeye düşenler: günün yalnız yarısı tatildir.</summary>
    public required int HolidayWorkHalfDays { get; init; }

    public required int HolidayWorkMinutes { get; init; }

    /// <summary>
    /// Tatil çalışmasının o günkü olağan çalışma süresini aşan ve ayrıca fazla çalışma olarak yazılmamış kısmı.
    /// </summary>
    public required int RestWorkExcessMinutes { get; init; }

    /// <summary>Ayın çalışılan son gününde geçerli haftalık çalışma süresi. Düzen girilmemişse boş.</summary>
    public required int? WeeklyMinutes { get; init; }

    /// <summary>Kişi ayın bir gününde bile kısmi süreli çalışıyor.</summary>
    public required bool IsPartTime { get; init; }

    public override string ToString() => nameof(TimesheetTotals);
}

/// <param name="Reason">Kayıt açılamadıysa boş.</param>
public sealed record MissingDaysByReason(MissingReason? Reason, int Days)
{
    public override string ToString() => nameof(MissingDaysByReason);
}
