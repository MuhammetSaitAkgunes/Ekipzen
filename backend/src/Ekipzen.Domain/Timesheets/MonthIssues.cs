using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Timesheets;

/// <summary>Bir ayda belirsiz kalanları ve uyarıları bulur.</summary>
internal sealed class MonthIssues(
    TimesheetMonth month, MonthSources sources, IReadOnlyList<TimesheetDay> days, TimesheetTotals totals)
{
    public IEnumerable<TimesheetIssue> Find() =>
        OfDays().Concat(OfLeaves()).Concat(sources.Entries.SelectMany(OfEntry)).Concat(OfTotals())
            .OrderByDescending(i => i.IsUnclear).ThenBy(i => i.Date);

    private IEnumerable<TimesheetIssue> OfDays()
    {
        if (days.FirstOrDefault(LacksPattern) is { } first)
        {
            yield return new(TimesheetIssueKind.WorkPatternMissing, first.Date);
        }

        foreach (var day in days.Where(d => d.WorkedMinutes > 0 && ScheduledMinutes(d) + d.WorkedMinutes > WorkTimeRules.DailyMinutes))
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

    private IEnumerable<TimesheetIssue> OfEntry(MonthEntry entry)
    {
        if (entry.Kind == TimesheetEntryKind.MealDays)
        {
            yield break;
        }

        var covered = days.Where(d => entry.Covers(d.Date)).ToList();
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

        if (!FitsDay(entry))
        {
            yield return new(TimesheetIssueKind.WorkDoesNotFitDay, entry.StartDate, entry.Id);
        }

        if (entry.Kind == TimesheetEntryKind.ExtraHours && WeekMinutes(entry.StartDate) + entry.Minutes > WorkTimeRules.WeeklyMinutes)
        {
            yield return new(TimesheetIssueKind.ExtraHoursAboveWeeklyLimit, entry.StartDate, entry.Id);
        }
    }

    /// <summary>Kayıttan sonra çalışma düzeni değişmiş olabilir. Düzeni olmayan gün ayrıca bildirilir.</summary>
    private bool FitsDay(MonthEntry entry) =>
        entry.Kind != TimesheetEntryKind.RestDayWork
        || sources.Schedule.DayOn(entry.StartDate)?.Kind is null or DayKind.WeeklyRest;

    private int WeekMinutes(DateOnly date)
    {
        var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        return Enumerable.Range(0, 7).Sum(i => sources.Schedule.DayOn(monday.AddDays(i))?.Minutes ?? 0);
    }

    private IEnumerable<TimesheetIssue> OfTotals()
    {
        if (sources.IsPartTime)
        {
            yield return new(TimesheetIssueKind.PartTimePremiumDays);
        }

        if (totals.MealDaysEntered && totals.MealDays > totals.WorkedDays)
        {
            yield return new(TimesheetIssueKind.MealDaysExceedWorkedDays);
        }

        if (totals.OvertimeMinutes > 0
            && sources.EarlierOvertimeMinutes + totals.OvertimeMinutes > TimesheetRules.YearlyOvertimeMinutes)
        {
            yield return new(TimesheetIssueKind.YearlyOvertimeExceeded);
        }
    }

    private static DateOnly Later(DateOnly a, DateOnly b) => a > b ? a : b;
}
