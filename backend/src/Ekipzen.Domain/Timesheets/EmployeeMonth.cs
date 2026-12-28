using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Timesheets;

/// <summary>
/// Bir personelin bir ayı: günleri, toplamları ve belirsiz kalanları. Herkes düzeninde yazdığı kadar çalışmış sayılır;
/// yalnız izin, resmî tatil ve puantaj kaydı günü değiştirir. Saklanmaz, izin iptal edilince ay da düzelir.
/// </summary>
public sealed class EmployeeMonth
{
    private readonly TimesheetMonth _month;
    private readonly MonthSources _sources;

    private EmployeeMonth(TimesheetMonth month, MonthSources sources)
    {
        (_month, _sources) = (month, sources);
        Periods = [.. sources.Periods.Where(p => p.Overlaps(month.First, month.Last))];
        Days = [.. month.Days.Select(DayOf)];
        Totals = Sum();
        Issues = [.. new MonthIssues(this, month, sources).Find()];
    }

    /// <summary>Ayda çalışılan dönemler, eskiden yeniye. Ay içinde çıkıp yeniden girende iki tanedir.</summary>
    public IReadOnlyList<EmploymentPeriod> Periods { get; }

    public IReadOnlyList<TimesheetDay> Days { get; }

    public TimesheetTotals Totals { get; }

    public IReadOnlyList<TimesheetIssue> Issues { get; }

    public static EmployeeMonth Calculate(TimesheetMonth month, MonthSources sources) => new(month, sources);

    /// <summary>
    /// Ayın yalnız bir dönemi; ötekinin günleri çalışma döneminin dışındadır. SGK'ya, ücrete ve bordroya her dönem ayrı girer.
    /// </summary>
    /// <param name="period"><see cref="Periods"/> içinden biri.</param>
    public EmployeeMonth In(EmploymentPeriod period) => Periods.Count == 1 ? this : new(_month, _sources.Within(period));

    private TimesheetDay DayOf(DateOnly date)
    {
        var holiday = HolidayCalendar.Find(date);
        if (!_sources.Periods.Any(p => p.Contains(date)))
        {
            return new TimesheetDay(date, TimesheetDayKind.OutsideEmployment, holiday);
        }

        // İzin, aynı güne düşen kaydın önüne geçer: önce devamsızlık yazılan gün için sonradan rapor gelebilir.
        if (_sources.Leaves.FirstOrDefault(l => !l.IsPending && l.Covers(date)) is { } leave)
        {
            return LeaveDay(date, holiday, leave.Type);
        }

        if (_sources.Entries.FirstOrDefault(e => e.Kind == TimesheetEntryKind.Absence && e.Covers(date)) is { } absence)
        {
            return new TimesheetDay(date, TimesheetDayKind.Missing, holiday, Reason: absence.Reason);
        }

        var worked = _sources.Entries.Where(e => e.Kind.IsWork() && e.Covers(date)).Sum(e => e.Minutes);
        return new TimesheetDay(date, ScheduledKind(date, holiday), holiday, WorkedMinutes: worked);
    }

    private TimesheetDay LeaveDay(DateOnly date, PublicHoliday? holiday, LeaveType? type)
    {
        if (type is null)
        {
            return new TimesheetDay(date, TimesheetDayKind.Unknown, holiday);
        }

        var reason = MissingReasonCatalog.Of(type);
        var kind = type switch
        {
            { IsAnnual: true } => AnnualLeaveKind(date, holiday),
            _ when reason is null => TimesheetDayKind.PaidLeave,
            _ => TimesheetDayKind.Missing,
        };
        return new TimesheetDay(date, kind, holiday, type, reason);
    }

    /// <summary>Hafta tatili ve tam gün resmî tatil izinden sayılmaz; <see cref="LeaveDays"/> ile aynı kural.</summary>
    private TimesheetDayKind AnnualLeaveKind(DateOnly date, PublicHoliday? holiday) => ScheduledKind(date, holiday) switch
    {
        TimesheetDayKind.Work or TimesheetDayKind.HalfHoliday or TimesheetDayKind.Off => TimesheetDayKind.AnnualLeave,
        var other => other,
    };

    /// <summary>Hafta tatiline rastlayan resmî tatil hafta tatili kalır; ayrıca ücret doğurmaz.</summary>
    private TimesheetDayKind ScheduledKind(DateOnly date, PublicHoliday? holiday) =>
        (_sources.Schedule.DayOn(date)?.Kind, holiday) switch
        {
            (null, _) => TimesheetDayKind.Unknown,
            (DayKind.WeeklyRest, _) => TimesheetDayKind.WeeklyRest,
            (_, { IsHalfDay: false }) => TimesheetDayKind.Holiday,
            (DayKind.Off, _) => TimesheetDayKind.Off,
            (_, { IsHalfDay: true }) => TimesheetDayKind.HalfHoliday,
            _ => TimesheetDayKind.Work,
        };

    private TimesheetTotals Sum()
    {
        var kinds = Days.CountBy(d => d.Kind).ToDictionary();
        int Count(TimesheetDayKind kind) => kinds.GetValueOrDefault(kind);

        var missing = Count(TimesheetDayKind.Missing);
        int? worked = Count(TimesheetDayKind.Unknown) > 0 ? null : Days.Count(d => d.IsWorked);
        var meals = _sources.Entries.FirstOrDefault(e => e.Kind == TimesheetEntryKind.MealDays);
        var restWork = CountedWork(TimesheetEntryKind.RestDayWork);
        var holidayWork = CountedWork(TimesheetEntryKind.HolidayWork);

        return new TimesheetTotals
        {
            PremiumDays = HasCertainPremium()
                ? TimesheetRules.PremiumDays(_month.Length, _month.Length - Count(TimesheetDayKind.OutsideEmployment) - missing)
                : null,
            WorkedDays = worked,
            MealDays = meals?.MealDays ?? worked,
            MealDaysEntered = meals is not null,
            WeeklyRestDays = Count(TimesheetDayKind.WeeklyRest),
            OffDays = Count(TimesheetDayKind.Off),
            HolidayDays = Count(TimesheetDayKind.Holiday),
            AnnualLeaveDays = Count(TimesheetDayKind.AnnualLeave),
            OtherPaidLeaveDays = Count(TimesheetDayKind.PaidLeave),
            MissingDays = missing,
            MissingByReason = [.. Days
                .Where(d => d.Kind == TimesheetDayKind.Missing)
                .GroupBy(d => d.Reason)
                .Select(r => new MissingDaysByReason(r.Key, r.Count()))],
            OvertimeMinutes = CountedWork(TimesheetEntryKind.Overtime).Sum(e => e.Minutes),
            ExtraHoursMinutes = CountedWork(TimesheetEntryKind.ExtraHours).Sum(e => e.Minutes),
            RestDayWorkDays = restWork.Count,
            RestDayWorkMinutes = restWork.Sum(e => e.Minutes),
            HolidayWorkDays = holidayWork.Count,
            HolidayWorkHalfDays = holidayWork.Count(e => IsHalfHoliday(e.StartDate)),
            HolidayWorkMinutes = holidayWork.Sum(e => e.Minutes),
            RestWorkExcessMinutes = restWork.Concat(holidayWork).Sum(ExcessMinutes),
            WeeklyMinutes = _sources.Schedule.WeeklyMinutesOn(LastEmployedDay()),
            IsPartTime = IsPartTime,
        };
    }

    private bool IsPartTime => Periods.Any(p => p.IsPartTime);

    private DateOnly LastEmployedDay() =>
        Days.LastOrDefault(d => d.Kind != TimesheetDayKind.OutsideEmployment)?.Date ?? _month.Last;

    private bool IsHalfHoliday(DateOnly date) => HolidayCalendar.Find(date) is { IsHalfDay: true };

    /// <remarks>Tatilin karşılığı gündür; aşan saat fazla çalışmadır ve ancak öyle yazılırsa ücreti çıkar.</remarks>
    private int ExcessMinutes(MonthEntry work)
    {
        var day = Math.Max(WorkTimeRules.NormalDayMinutes, _sources.Schedule.DayOn(work.StartDate)?.Minutes ?? 0);
        var covered = IsHalfHoliday(work.StartDate) ? day / 2 : day;
        var overtime = _sources.Entries
            .Where(e => e.Kind == TimesheetEntryKind.Overtime && e.StartDate == work.StartDate).Sum(e => e.Minutes);
        return Math.Max(0, work.Minutes - covered - overtime);
    }

    /// <summary>Düzeni bilinmeyen gün ücretlidir, prim gününü değiştirmez; açılamayan izin ise ücretsiz olabilir.</summary>
    private bool HasCertainPremium() =>
        !IsPartTime && !_sources.Leaves.Any(l => !l.IsPending && l.Type is null);

    /// <summary>Günü izne dönen ya da çalışma döneminin dışında kalan çalışma toplama girmez.</summary>
    private List<MonthEntry> CountedWork(TimesheetEntryKind kind) =>
        [.. _sources.Entries.Where(e => e.Kind == kind && Days[e.StartDate.Day - 1].WorkedMinutes > 0)];
}
