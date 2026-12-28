namespace Ekipzen.Domain.Leave;

/// <summary>Bir personelin herhangi bir günü hangi çalışma düzeniyle geçirdiği.</summary>
/// <param name="patterns">Firmanın düzenleri ve en az bu personelin kendi düzenleri.</param>
/// <param name="employeeId">Günleri sorulan kişi.</param>
public sealed class WorkSchedule(IEnumerable<WorkPattern> patterns, int employeeId)
{
    /// <summary>Kişinin kendi düzeni başladığı günden itibaren firmanınkinin yerine geçer, hangisi yeni olursa olsun.</summary>
    private readonly List<WorkPattern> _inPrecedence =
    [
        .. patterns
            .Where(p => p.EmployeeId is null || p.EmployeeId == employeeId)
            .OrderBy(p => p.EmployeeId is null)
            .ThenByDescending(p => p.EffectiveFrom),
    ];

    /// <returns>O günü kapsayan düzen yoksa <c>null</c>.</returns>
    public WorkPatternDay? DayOn(DateOnly date) => PatternOn(date)?.Days.Single(d => d.Day == date.DayOfWeek);

    /// <summary>O gün geçerli düzenin haftalık çalışma süresi.</summary>
    public int? WeeklyMinutesOn(DateOnly date) => PatternOn(date)?.Days.Sum(d => d.Minutes);

    private WorkPattern? PatternOn(DateOnly date) => _inPrecedence.Find(p => p.EffectiveFrom <= date);
}
