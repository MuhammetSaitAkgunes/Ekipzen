using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Timesheets;

/// <summary>Bir ayda belirsiz kalanları ve uyarıları bulur.</summary>
internal sealed class MonthIssues(EmployeeMonth result, TimesheetMonth month, MonthSources sources)
{
    private readonly IReadOnlyList<TimesheetDay> _days = result.Days;
    private readonly TimesheetTotals _totals = result.Totals;

    public IEnumerable<TimesheetIssue> Find() =>
        OfDays().Concat(OfLeaves()).Concat(sources.Entries.SelectMany(OfEntry)).Concat(OfTotals())
            .OrderByDescending(i => i.IsUnclear).ThenBy(i => i.Date);

    private IEnumerable<TimesheetIssue> OfDays()
    {
        if (_days.FirstOrDefault(LacksPattern) is { } first)
        {
            yield return new(TimesheetIssueKind.WorkPatternMissing, first.Date);
        }

        foreach (var day in _days.Where(d => d.WorkedMinutes > 0 && ScheduledMinutes(d) + d.WorkedMinutes > WorkTimeRules.DailyMinutes))
        {
            yield return new(TimesheetIssueKind.DailyLimitExceeded, day.Date);
        }
    }

    private bool LacksPattern(TimesheetDay day) =>
        day.Kind == TimesheetDayKind.Unknown && sources.Schedule.DayOn(day.Date) is null;

    private int ScheduledMinutes(TimesheetDay day) => day.Kind switch
    {
        TimesheetDayKind.Work => sources.Schedule.DayOn(day.Date)!.Minutes,
        TimesheetDayKind.HalfHoliday => sources.Schedule.DayOn(day.Date)!.Minutes / 2,
        _ => 0,
    };

    private IEnumerable<TimesheetIssue> OfLeaves() => sources.Leaves
        .Where(l => l.IsPending || l.Type is null)
        .Select(l => new TimesheetIssue(
            l.IsPending ? TimesheetIssueKind.LeavePending : TimesheetIssueKind.LeaveUnreadable, Later(l.StartDate, month.First)));

    private IEnumerable<TimesheetIssue> OfEntry(MonthEntry entry) =>
        entry.Kind == TimesheetEntryKind.MealDays ? [] : OfDaysCovered(entry).Concat(OfWork(entry));

    private IEnumerable<TimesheetIssue> OfDaysCovered(MonthEntry entry)
    {
        var covered = _days.Where(d => entry.Covers(d.Date)).ToList();
        if (covered.Find(d => d.Kind == TimesheetDayKind.OutsideEmployment) is { } outside)
        {
            yield return new(TimesheetIssueKind.EntryOutsideEmployment, outside.Date, entry.Id);
        }

        if (covered.Find(d => sources.Leaves.Any(l => !l.IsPending && l.Covers(d.Date))) is { } onLeave)
        {
            yield return new(TimesheetIssueKind.EntryOverlapsLeave, onLeave.Date, entry.Id);
        }

        if (entry is { Kind: TimesheetEntryKind.Absence, Reason: null })
        {
            yield return new(TimesheetIssueKind.EntryUnreadable, covered[0].Date, entry.Id);
        }
    }

    private IEnumerable<TimesheetIssue> OfWork(MonthEntry entry)
    {
        if (!FitsDay(entry))
        {
            yield return new(TimesheetIssueKind.WorkDoesNotFitDay, entry.StartDate, entry.Id);
        }

        if (entry.Kind is TimesheetEntryKind.Overtime or TimesheetEntryKind.ExtraHours && LacksRestDayWork(entry.StartDate))
        {
            yield return new(TimesheetIssueKind.OvertimeOnRestDay, entry.StartDate, entry.Id);
        }

        if (entry.Kind == TimesheetEntryKind.ExtraHours && WeekMinutesUpTo(entry.StartDate) > WorkTimeRules.WeeklyMinutes)
        {
            yield return new(TimesheetIssueKind.ExtraHoursAboveWeeklyLimit, entry.StartDate, entry.Id);
        }
    }

    /// <summary>Kayıttan sonra çalışma düzeni değişmiş olabilir. Düzeni olmayan gün ayrıca bildirilir.</summary>
    private bool FitsDay(MonthEntry entry) => entry.Kind switch
    {
        TimesheetEntryKind.RestDayWork => sources.Schedule.DayOn(entry.StartDate)?.Kind is null or DayKind.WeeklyRest,
        TimesheetEntryKind.HolidayWork => !IsWeeklyRest(entry.StartDate),
        _ => true,
    };

    private bool IsWeeklyRest(DateOnly date) => sources.Schedule.DayOn(date)?.Kind == DayKind.WeeklyRest;

    private bool LacksRestDayWork(DateOnly date) =>
        (IsWeeklyRest(date) || HolidayCalendar.Find(date) is not null)
        && !sources.Entries.Any(e =>
            e.StartDate == date && e.Kind is TimesheetEntryKind.RestDayWork or TimesheetEntryKind.HolidayWork);

    /// <summary>Haftanın düzendeki süresi ile o güne kadarki fazla süreli çalışması.</summary>
    /// <remarks>Haftanın öteki aya düşen günlerindeki kayıtlar okunmadığı için sayılmaz.</remarks>
    private int WeekMinutesUpTo(DateOnly date)
    {
        var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        return Enumerable.Range(0, 7).Sum(i => sources.Schedule.DayOn(monday.AddDays(i))?.Minutes ?? 0)
            + sources.Entries
                .Where(e => e.Kind == TimesheetEntryKind.ExtraHours && e.StartDate >= monday && e.StartDate <= date)
                .Sum(e => e.Minutes);
    }

    private IEnumerable<TimesheetIssue> OfTotals()
    {
        if (_totals.IsPartTime)
        {
            yield return new(TimesheetIssueKind.PartTimePremiumDays);
        }

        if (_totals.MealDaysEntered && _totals.MealDays > _totals.WorkedDays)
        {
            yield return new(TimesheetIssueKind.MealDaysExceedWorkedDays);
        }

        if (_totals.MealDaysEntered && result.Periods.Count > 1)
        {
            yield return new(TimesheetIssueKind.MealDaysInTwoPeriods);
        }

        if (_totals.OvertimeMinutes > 0
            && sources.EarlierOvertimeMinutes + _totals.OvertimeMinutes > TimesheetRules.YearlyOvertimeMinutes)
        {
            yield return new(TimesheetIssueKind.YearlyOvertimeExceeded);
        }
    }

    private static DateOnly Later(DateOnly a, DateOnly b) => a > b ? a : b;
}
