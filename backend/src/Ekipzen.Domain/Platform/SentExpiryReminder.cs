namespace Ekipzen.Domain.Platform;

/// <summary>
/// Bir kişiye bir belgenin süresi için haber verildiği. Aynı haberin ikinci kez gitmemesi buna dayanır. İleti birden
/// çok firmayı toplayabildiği için firma veritabanında değil buradadır; yalnız numara ve tarih taşır.
/// </summary>
public sealed class SentExpiryReminder
{
    public int Id { get; private set; }

    public required string UserId { get; init; }

    public required int TenantId { get; init; }

    /// <summary>Belgenin, firmanın kendi veritabanındaki numarası.</summary>
    public required int DocumentId { get; init; }

    /// <summary>Haber verilen son tarih. Belgenin tarihi değişirse yeni tarih için yeniden haber verilir.</summary>
    public required DateOnly ExpiresOn { get; init; }

    /// <summary>Hangi basamakta haber verildiği: son tarihe kalan gün.</summary>
    public required int Stage { get; init; }

    public required DateTime SentAtUtc { get; init; }
}
