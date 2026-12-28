using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Timesheets;

/// <param name="Kind">Günün nasıl sayıldığı.</param>
/// <param name="Holiday">O güne rastlayan resmî tatil; gün hafta tatili ya da izin sayılsa da yazar.</param>
/// <param name="Leave">Günü belirleyen onaylı izin.</param>
/// <param name="Reason">Eksik günün nedeni; kayıt açılamadıysa boş.</param>
/// <param name="WorkedMinutes">Düzenin dışında yazılan çalışma.</param>
public sealed record TimesheetDay(
    DateOnly Date, TimesheetDayKind Kind, PublicHoliday? Holiday = null, LeaveType? Leave = null,
    MissingReason? Reason = null, int WorkedMinutes = 0)
{
    /// <summary>Kişi o gün fiilen çalıştı mı? Yarım gün de bir gündür.</summary>
    public bool IsWorked => Kind is TimesheetDayKind.Work or TimesheetDayKind.HalfHoliday || WorkedMinutes > 0;

    public override string ToString() => nameof(TimesheetDay);
}

public enum TimesheetDayKind
{
    /// <summary>Kişi o gün firmada çalışmıyor: işe girişten önce ya da ayrılıştan sonra.</summary>
    OutsideEmployment,

    /// <summary>Çalışma düzeni yok ya da izin kaydı okunamıyor; gün hiçbir toplama girmez.</summary>
    Unknown,

    Work,

    /// <summary>Arife: yarım gün çalışılır, yarım gün tatildir.</summary>
    HalfHoliday,

    Holiday,

    WeeklyRest,

    /// <summary>Çalışılmayan ama hafta tatili de olmayan gün, ör. cumartesi.</summary>
    Off,

    AnnualLeave,

    /// <summary>Ücretini işverenin ödediği öteki izinler.</summary>
    PaidLeave,

    /// <summary>Ücreti ödenmeyen gün: eksik gün kaydı, rapor ya da ücretsiz izin.</summary>
    Missing,
}
