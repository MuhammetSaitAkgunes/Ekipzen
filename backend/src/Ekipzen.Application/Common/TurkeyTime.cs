namespace Ekipzen.Application.Common;

public static class TurkeyTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    /// <summary>Sunucu UTC'de çalışır; gece yarısından sonra bugünün tarihi ileride sayılmasın.</summary>
    public static DateOnly TodayInTurkey(this TimeProvider clock) =>
        clock.GetUtcNow().UtcDateTime.DayInTurkey();

    /// <summary>UTC bir anın Türkiye'deki günü.</summary>
    public static DateOnly DayInTurkey(this DateTime utc) => DateOnly.FromDateTime(utc + Offset);
}
