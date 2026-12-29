using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Reminders;

/// <summary>Seçili firmaya hatırlatma: ön izleme, gönderme ve WhatsApp numarası.</summary>
public interface ICompanyReminders
{
    Task<ReminderPreviewDto> PreviewAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Metni yeniden kurar, ekranda görülenle aynıysa e-postayı yollar ve WhatsApp bağlantısını döner. Gitmeyen e-posta hata
    /// değildir, sonuçta yazar: WhatsApp yine de açılabilmeli.
    /// </summary>
    /// <param name="requestId">Aynı gönderim yinelenirse ikinci bir e-posta gitmez.</param>
    /// <param name="fingerprint">Ekranda görülen hatırlatmanın <see cref="ReminderPreviewDto.Fingerprint"/> değeri.</param>
    /// <param name="cancellationToken">Yalnız gönderim başlayana kadar geçerlidir.</param>
    /// <exception cref="ConflictException">Beklenenler, alıcılar ya da numara değişmiş, ya da bu arada başkası hatırlatmış.</exception>
    Task<ReminderResultDto> SendAsync(Guid requestId, string fingerprint, CancellationToken cancellationToken);

    /// <param name="number">Bağlantı biçiminde numara; boşsa kayıtlı numara silinir.</param>
    /// <param name="version">Hiç yazılmamış numarada boş.</param>
    /// <exception cref="ConflictException">Numara bu arada değişmiş.</exception>
    Task SaveWhatsAppNumberAsync(string? number, byte[]? version, CancellationToken cancellationToken);
}

/// <summary>Gönderilecek hatırlatma, olduğu gibi.</summary>
/// <param name="Text">E-postanın metni. WhatsApp'ınki de budur, sığmazsa kısaltılır.</param>
/// <param name="OmittedFromWhatsApp">WhatsApp metnine sığmayan belge sayısı.</param>
/// <param name="Recipients">E-postayı alacak firma yetkilileri.</param>
/// <param name="HasInvitedAdmin">Davet edilmiş ama girişini yapmamış yetkili var; ona gitmez, adresin sahibi olduğu bilinmiyor.</param>
/// <param name="WhatsAppNumber">Yazılmamışsa boş.</param>
/// <param name="WhatsAppVersion">Numarayı düzelten istek geri gönderir.</param>
/// <param name="Fingerprint">Gönderme isteğiyle geri gelir. Hatırlatılacak bir şey ya da ulaşılacak bir yol yoksa boş.</param>
public sealed record ReminderPreviewDto(
    string Text, int OmittedFromWhatsApp, IReadOnlyList<ReminderRecipientDto> Recipients, bool HasInvitedAdmin,
    string? WhatsAppNumber, byte[]? WhatsAppVersion, string? Fingerprint, ReminderDto? LastReminder)
{
    public override string ToString() => nameof(ReminderPreviewDto);
}

public sealed record ReminderRecipientDto(string Name, string Email)
{
    public override string ToString() => nameof(ReminderRecipientDto);
}

/// <param name="WhatsAppLink">Metni yazılı bağlantı; numara yoksa ya da yinelenen gönderimde görülenden başka bir metin çıkacaksa boş.</param>
public sealed record ReminderResultDto(ReminderDto Reminder, string? WhatsAppLink)
{
    public override string ToString() => nameof(ReminderResultDto);
}
