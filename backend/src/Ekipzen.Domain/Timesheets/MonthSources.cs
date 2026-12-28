using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Timesheets;

/// <summary>Bir personelin bir ayını belirleyen her şey.</summary>
/// <param name="Periods">Bütün çalışma dönemleri; yeniden işe alınanın aynı ayda iki dönemi olabilir.</param>
/// <param name="Schedule">Hangi gün çalıştığı.</param>
/// <param name="Leaves">Aya değen bekleyen ve onaylı izinler.</param>
/// <param name="Entries">Aya değen, geri alınmamış puantaj kayıtları.</param>
/// <param name="IsPartTime">Aya değen bir döneminde kısmi süreli çalışıyor.</param>
/// <param name="EarlierOvertimeMinutes">Yılın önceki aylarındaki fazla çalışma.</param>
public sealed record MonthSources(
    IReadOnlyList<EmploymentPeriod> Periods,
    WorkSchedule Schedule,
    IReadOnlyList<MonthLeave> Leaves,
    IReadOnlyList<MonthEntry> Entries,
    bool IsPartTime = false,
    int EarlierOvertimeMinutes = 0);

/// <param name="Type">Kayıt açılamadıysa boş.</param>
public sealed record MonthLeave(DateOnly StartDate, DateOnly EndDate, LeaveType? Type, bool IsPending)
{
    public bool Covers(DateOnly date) => StartDate <= date && date <= EndDate;

    public override string ToString() => nameof(MonthLeave);
}

/// <param name="Reason">Eksik günde neden; kayıt açılamadıysa boş.</param>
public sealed record MonthEntry(
    int Id, TimesheetEntryKind Kind, DateOnly StartDate, DateOnly EndDate, int Minutes = 0, int MealDays = 0,
    MissingReason? Reason = null)
{
    public bool Covers(DateOnly date) => StartDate <= date && date <= EndDate;

    public override string ToString() => nameof(MonthEntry);
}
