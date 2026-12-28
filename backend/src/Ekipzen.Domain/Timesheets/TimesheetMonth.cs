namespace Ekipzen.Domain.Timesheets;

/// <summary>Puantajın bir ayı.</summary>
public readonly record struct TimesheetMonth(int Year, int Month)
{
    public DateOnly First => new(Year, Month, 1);

    public DateOnly Last => First.AddMonths(1).AddDays(-1);

    public int Length => Last.Day;

    public IEnumerable<DateOnly> Days
    {
        get
        {
            var first = First;
            return Enumerable.Range(0, Length).Select(first.AddDays);
        }
    }

    public static TimesheetMonth Of(DateOnly date) => new(date.Year, date.Month);
}
