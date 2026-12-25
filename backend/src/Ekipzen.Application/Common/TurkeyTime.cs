namespace Ekipzen.Application.Common;

public static class TurkeyTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    /// <summary>Sunucu UTC'de çalışır; gece yarısından sonra bugünün tarihi ileride sayılmasın.</summary>
    public static DateOnly TodayInTurkey(this TimeProvider clock) =>
        DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(Offset).DateTime);
}
