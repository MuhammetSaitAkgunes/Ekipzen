using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Domain.Reminders;

/// <summary>Bitmiş olup işi (kapanışı ya da bordro onayı) tamamlanmamış aylar.</summary>
public static class AwaitedMonths
{
    /// <summary>
    /// Biten son ay her zaman beklenir. Daha eskiler, ancak firmanın Ekipzen'de kapattığı ilk aydan sonraysa: Ekipzen'e yıl
    /// ortasında geçen firmadan geçmiş ayları istenmez.
    /// </summary>
    /// <param name="lastFinished">Biten son ay.</param>
    /// <param name="earliest">Kapatılan ilk ay; hiç kapatılmadıysa boş.</param>
    /// <param name="isAwaited">Ayın işi hem yapılabilir hem de eksik mi?</param>
    /// <returns>Eskiden yeniye.</returns>
    public static IReadOnlyList<DateOnly> Find(TimesheetMonth lastFinished, DateOnly? earliest, Func<TimesheetMonth, bool> isAwaited)
    {
        var last = lastFinished.First;
        var months = new List<DateOnly>();
        for (var month = earliest < last ? earliest.Value : last; month <= last; month = month.AddMonths(1))
        {
            if (isAwaited(TimesheetMonth.Of(month)))
            {
                months.Add(month);
            }
        }

        return months;
    }
}
