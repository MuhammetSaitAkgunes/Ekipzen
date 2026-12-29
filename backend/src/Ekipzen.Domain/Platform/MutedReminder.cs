namespace Ekipzen.Domain.Platform;

/// <summary>
/// Müşavirin kapattığı bir hatırlatma türü. Satır varsa kapalıdır, yoksa açık: yeni firma da yeni müşavir de hepsi açık başlar.
/// </summary>
public sealed class MutedReminder
{
    public int Id { get; private set; }

    public required string UserId { get; init; }

    /// <summary>Boşsa müşavirin bütün firmaları, sonradan eklenecekler de.</summary>
    public required int? TenantId { get; init; }

    /// <summary>Tek bir tür.</summary>
    public required ReminderCategories Category { get; init; }
}
