using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Leave;

/// <summary>
/// Yıllık izin defterinin bir satırı. Yazıldıktan sonra değişmez; yanlış, ters yönde yeni bir satırla düzelir.
/// Tarihi hangi çalışma dönemine düşüyorsa o döneme aittir. Hizmet yılının kazandırdığı izin burada durmaz,
/// okunurken hesaplanır (<see cref="LeaveAccount"/>).
/// </summary>
public sealed class LeaveMovement : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    public Employee? Employee { get; private set; }

    public required LeaveMovementKind Kind { get; init; }

    /// <summary>Bakiyenin değiştiği gün. İznin kullanımında ve iadesinde iznin ilk günüdür.</summary>
    public required DateOnly Date { get; init; }

    /// <summary>Artı bakiyeyi artırır, eksi azaltır. Yarım gün olabilir.</summary>
    public required decimal Days { get; init; }

    public int? LeaveRequestId { get; init; }

    /// <summary>Elle girilen satırda formun kendi numarası; aynı gönderim ikinci bir satır açamaz.</summary>
    public Guid? CreationRequestId { get; init; }

    public string? NoteProtected { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }
}

public enum LeaveMovementKind
{
    /// <summary>Ekipzen'den önceki bakiye. O günün sonunda kalan izindir, önceki hak edişlerin yerine geçer.</summary>
    Opening,

    /// <summary>Elle artırma ya da azaltma: sözleşmenin verdiği fazla izin, ayrılırken ücreti ödenen izin, yazım hatası.</summary>
    Adjustment,

    /// <summary>Onaylanan yıllık izin.</summary>
    Usage,

    /// <summary>İptal edilen iznin geri dönüşü; kullanımın aynısı ve ters işaretlisi.</summary>
    UsageReversal,
}
