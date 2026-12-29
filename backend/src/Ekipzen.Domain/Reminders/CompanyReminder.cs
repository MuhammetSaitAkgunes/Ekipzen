using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Reminders;

/// <summary>
/// Müşavirin firmaya yaptığı bir hatırlatma: kim, ne zaman, hangi yoldan. Metni saklanmaz; çalışan ve belge adı taşır.
/// </summary>
/// <remarks>
/// Satır e-postadan önce yazılır, sonucu sonra eklenir. Uygulama arada durursa ne gönderildi ne gönderilemedi sayılan
/// ileti kalır; ekran onun için "bilinmiyor" der.
/// </remarks>
public sealed class CompanyReminder : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>
    /// Firmanın kaçıncı hatırlatması. Aynı anda basan iki kişiden ikincisi aynı numarayı yazamaz; firmaya art arda iki ileti
    /// gitmemesi buna dayanır.
    /// </summary>
    public required int Number { get; init; }

    /// <summary>Gönderme isteğinin kendi numarası; aynı gönderim ikinci bir ileti çıkarmaz.</summary>
    public required Guid CreationRequestId { get; init; }

    public required DateTime RemindedAtUtc { get; init; }

    public required string RemindedByUserId { get; init; }

    /// <summary>O andaki adı: hesap platform veritabanındadır ve sonradan değişebilir.</summary>
    public required string RemindedByName { get; init; }

    /// <summary>E-postanın gideceği firma yetkilisi sayısı; hiçbiri girişini yapmamışsa sıfır.</summary>
    public required int Recipients { get; init; }

    public int EmailsSent { get; private set; }

    public int EmailsFailed { get; private set; }

    /// <summary>WhatsApp metni hazırlandı. Gönder'e müşavir kendisi bastığı için gidip gitmediği bilinmez.</summary>
    public required bool HasWhatsApp { get; init; }

    public void RecordEmails(int sent, int failed) => (EmailsSent, EmailsFailed) = (sent, failed);
}
