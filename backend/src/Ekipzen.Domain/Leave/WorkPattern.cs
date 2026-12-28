using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Leave;

/// <summary>
/// Haftalık çalışma düzeni ve geçerli olduğu ilk gün. Firmanındır; farklı çalışan personelin kendi düzeni olur.
/// Düzen değişince eskisi silinmez, yeni tarihle ikincisi eklenir: geçmiş günler kendi düzeniyle okunur
/// (<see cref="WorkSchedule"/>).
/// </summary>
public sealed class WorkPattern : ITenantScoped
{
    private readonly List<WorkPatternDay> _days = [];

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Boşsa firmanın düzenidir.</summary>
    public int? EmployeeId { get; init; }

    /// <summary>Bir sonraki düzenin tarihine kadar geçerlidir.</summary>
    public required DateOnly EffectiveFrom { get; init; }

    /// <summary>Haftanın yedi günü. Sorguda istenmediyse (<c>Include</c>) boş görünür.</summary>
    public IReadOnlyList<WorkPatternDay> Days => _days;

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];

    public void SetDay(DayOfWeek day, DayKind kind, int minutes)
    {
        var row = _days.Find(d => d.Day == day);
        if (row is null)
        {
            row = new WorkPatternDay { Day = day };
            _days.Add(row);
        }

        row.Kind = kind;
        row.Minutes = minutes;
    }
}

public sealed class WorkPatternDay : ITenantScoped
{
    public int WorkPatternId { get; private set; }

    public int TenantId { get; private set; }

    public required DayOfWeek Day { get; init; }

    public DayKind Kind { get; set; }

    /// <summary>Ara dinlenmesi hariç çalışma süresi. Çalışılmayan günde sıfırdır.</summary>
    public int Minutes { get; set; }
}

public enum DayKind
{
    Work,

    /// <summary>Hafta tatili. Yıllık izinden sayılmaz.</summary>
    WeeklyRest,

    /// <summary>
    /// Çalışılmayan ama hafta tatili de olmayan gün, ör. beş günlük işyerinde cumartesi. Yıllık izinden sayılır.
    /// </summary>
    /// <remarks>
    /// Yargıtay 9. HD, 02.03.2021, E. 2021/897 K. 2021/5272 (okundu: 28.12.2026): cumartesi sözleşmede hafta tatili
    /// sayılmamışsa iş günüdür. Sözleşme hafta tatili diyorsa firma o günü <see cref="WeeklyRest"/> seçer.
    /// </remarks>
    Off,
}
