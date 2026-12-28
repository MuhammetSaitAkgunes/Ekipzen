namespace Ekipzen.Domain.Leave;

/// <summary>Bir iznin kaç gün sayıldığını kişinin çalışma düzeniyle ve resmî tatillerle hesaplar.</summary>
/// <param name="schedule">İzne çıkan kişinin günleri.</param>
public sealed class LeaveDays(WorkSchedule schedule)
{
    /// <summary>Yıllık iznin sayılması için eksik olan bilgi; eksik yoksa <c>null</c>.</summary>
    public LeaveDaysGap? FindGap(LeaveType type, DateOnly start, DateOnly end)
    {
        if (!type.IsAnnual)
        {
            return null;
        }

        if (!HolidayCalendar.Covers(start, end))
        {
            return LeaveDaysGap.HolidayCalendar;
        }

        return schedule.DayOn(start) is null ? LeaveDaysGap.WorkPattern : null;
    }

    /// <summary>
    /// Yıllık izinde hafta tatili ve resmî tatil günleri sayılmaz, yarım gün tatil yarım gün sayılır. Öteki türler
    /// takvim günüdür.
    /// </summary>
    /// <remarks>
    /// Yıllık izin: 4857 md. 56/5. Kanun öteki izinlerde tatilleri ayırmadığı için onlarda bütün günler sayılır.
    /// </remarks>
    /// <returns><see cref="FindGap"/> bir eksik buluyorsa <c>null</c>.</returns>
    public decimal? Count(LeaveType type, DateOnly start, DateOnly end)
    {
        if (FindGap(type, start, end) is not null)
        {
            return null;
        }

        var length = end.DayNumber - start.DayNumber + 1;
        return type.IsAnnual
            ? Enumerable.Range(0, length).Sum(i => AnnualShareOf(start.AddDays(i)))
            : length;
    }

    private decimal AnnualShareOf(DateOnly date)
    {
        if (schedule.DayOn(date)!.Kind == DayKind.WeeklyRest)
        {
            return 0;
        }

        return HolidayCalendar.Find(date) switch
        {
            null => 1,
            { IsHalfDay: true } => 0.5m,
            _ => 0,
        };
    }
}

public enum LeaveDaysGap
{
    /// <summary>İzin, girilmiş ilk çalışma düzeninden önce başlıyor ya da hiç düzen yok.</summary>
    WorkPattern,

    /// <summary>İzin, takvimde olmayan bir yıla giriyor.</summary>
    HolidayCalendar,
}
