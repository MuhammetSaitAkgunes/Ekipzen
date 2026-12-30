using Ekipzen.Domain.Payroll.Statutory;

namespace Ekipzen.Domain.Documents;

/// <summary>Kanunun ya da yönetmeliğin bazı belge türleri için koyduğu en kısa saklama süresi. Firma altına inemez.</summary>
public sealed record RetentionMinimum
{
    public required int Years { get; init; }

    public required RetentionStart Start { get; init; }

    /// <summary>Kuralın yürürlüğe girdiği gün. Değişince eski satır durur, aynı türlerle yenisi eklenir.</summary>
    public required DateOnly From { get; init; }

    /// <summary>Metinlerin okunduğu gün.</summary>
    public required DateOnly CheckedOn { get; init; }

    public required IReadOnlyList<StatutorySource> Sources { get; init; }

    /// <summary><see cref="DocumentCatalog"/> içindeki kodlar.</summary>
    public required IReadOnlyList<string> Types { get; init; }

    /// <summary>Belgenin saklanması gereken son gün.</summary>
    public DateOnly KeptUntil(DateOnly leftOn) => Start == RetentionStart.NextCalendarYear
        ? new DateOnly(leftOn.Year + Years, 12, 31)
        : leftOn.AddYears(Years);
}

public enum RetentionStart
{
    /// <summary>Son çalışma günü.</summary>
    LeavingDay,

    /// <summary>Ayrılışın olduğu yılı izleyen yılın ilk günü.</summary>
    NextCalendarYear,
}
