namespace Ekipzen.Domain.Platform;

/// <summary>
/// Bir kişiye bir firma için kendiliğinden giden hatırlatma. Haftalık sıra ve aynı gün ikinci iletinin gitmemesi buna dayanır.
/// İletinin metni saklanmaz; yalnız türü, günü ve sonucu durur.
/// </summary>
/// <remarks>
/// Satır e-postadan önce kesinleşir, sonucu sonra yazılır. Uygulama arada durursa <see cref="EmailOutcome.Unknown"/> kalır ve ileti
/// yinelenmez: gitmiş olabilir.
/// </remarks>
public sealed class SentReminder
{
    public int Id { get; private set; }

    public required string UserId { get; init; }

    public required int TenantId { get; init; }

    /// <summary>Kişinin o andaki rolü: yetkiliye giden firmaya, müşavire giden kendisine hatırlatmadır.</summary>
    public required AccessRole Role { get; init; }

    /// <summary>Türkiye'deki gün. Aynı kişiye aynı firma için günde tek satır olur.</summary>
    public required DateOnly SentOn { get; init; }

    public DateTime SentAtUtc { get; private set; }

    public ReminderCategories Categories { get; private set; }

    public EmailOutcome Outcome { get; private set; }

    /// <summary>Gönderim başlıyor. Gitmediği kesinleşmiş ileti aynı gün aynı satırla yeniden denenir.</summary>
    public void Start(ReminderCategories categories, DateTime nowUtc) =>
        (Categories, SentAtUtc, Outcome) = (categories, nowUtc, EmailOutcome.Unknown);

    public void Finish(EmailOutcome outcome) => Outcome = outcome;
}

public enum EmailOutcome
{
    /// <summary>Gitmiş de olabilir: yolda kesildi ya da uygulama durdu.</summary>
    Unknown,

    Sent,

    /// <summary>Kesin gitmedi.</summary>
    Failed,
}
