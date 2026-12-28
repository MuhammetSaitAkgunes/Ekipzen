using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Leave;

/// <summary>Kesintisiz bir çalışma dönemi ve öncesindeki hizmet.</summary>
/// <param name="Start">İşe giriş.</param>
/// <param name="End">Son çalışma günü; süren dönemde boştur.</param>
/// <param name="EarlierYears">Önceki dönemlerde tamamlanan hizmet yılı.</param>
/// <param name="EarlierDays">Önceki dönemlerden artan, bir yılı doldurmamış günler.</param>
public sealed record EmploymentPeriod(DateOnly Start, DateOnly? End, int EarlierYears, int EarlierDays)
{
    public bool IsPartTime { get; init; }

    /// <summary>
    /// Kişinin bütün dönemleri, eskiden yeniye. Aynı işverendeki süreler birleşir: önceki dönemde sekiz ay
    /// çalışan, döndükten dört ay sonra bir yılını doldurur.
    /// </summary>
    /// <remarks>4857 md. 54/1 (mevzuat.gov.tr, okundu: 28.12.2026).</remarks>
    /// <param name="employee">Önceki dönemleriyle okunmuş personel.</param>
    public static IReadOnlyList<EmploymentPeriod> Of(Employee employee)
    {
        var periods = new List<EmploymentPeriod>();
        var (years, days) = (0, 0);
        foreach (var past in employee.PastEmployments.OrderBy(p => p.HireDate))
        {
            var period = new EmploymentPeriod(past.HireDate, past.TerminationDate, years, days)
            {
                IsPartTime = past.WorkType == WorkType.PartTime,
            };
            periods.Add(period);
            (years, days) = period.ServiceAtEnd(past.TerminationDate);
        }

        periods.Add(new EmploymentPeriod(employee.HireDate, employee.TerminationDate, years, days)
        {
            IsPartTime = employee.WorkType == WorkType.PartTime,
        });
        return periods;
    }

    public bool Contains(DateOnly date) => date >= Start && (End is null || date <= End);

    /// <summary>Aralığın en az bir günü bu dönemde mi?</summary>
    public bool Overlaps(DateOnly first, DateOnly last) => Start <= last && (End is null || End >= first);

    /// <summary>
    /// Bu dönemde <paramref name="through"/> gününe kadar doldurulan hizmet yılları. Yılın dolduğu gün dönem bitmişse
    /// hak son çalışma gününde doğar.
    /// </summary>
    public IEnumerable<(DateOnly EarnedOn, int ServiceYears)> CompletedYears(DateOnly through)
    {
        var last = End is { } end && end < through ? end : through;
        for (var year = 1; ; year++)
        {
            var anniversary = Anniversary(year);
            if (End is { } final && anniversary == final.AddDays(1))
            {
                anniversary = final;
            }

            if (anniversary > last)
            {
                yield break;
            }

            yield return (anniversary, EarlierYears + year);
        }
    }

    private DateOnly Anniversary(int year) => Start.AddDays(-EarlierDays).AddYears(year);

    private (int Years, int Days) ServiceAtEnd(DateOnly end)
    {
        var completed = CompletedYears(end).Count();
        return (EarlierYears + completed, end.DayNumber + 1 - Anniversary(completed).DayNumber);
    }
}
