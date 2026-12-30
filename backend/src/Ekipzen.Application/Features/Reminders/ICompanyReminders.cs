using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Reminders;

/// <summary>Seçili firmaya elle hatırlatma: ön izleme, gönderme, geçmiş ve WhatsApp numarası.</summary>
public interface ICompanyReminders
{
    Task<ReminderPreviewDto> PreviewAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Metni yeniden kurar, ekranda görülenle aynıysa yalnız istenen yoldan hatırlatır: e-postayı yollar ya da WhatsApp bağlantısını
    /// döner. Gitmeyen e-posta hata değildir, sonuçta yazar.
    /// </summary>
    /// <param name="requestId">Aynı gönderim yinelenirse ikinci bir e-posta gitmez.</param>
    /// <param name="channel">Hatırlatmanın yolu.</param>
    /// <param name="fingerprint">Ekranda görülen iletinin, o yola ait özeti.</param>
    /// <param name="cancellationToken">Yalnız gönderim başlayana kadar geçerlidir.</param>
    /// <exception cref="ConflictException">Beklenenler, alıcılar ya da numara değişmiş, ya da bu arada başka bir hatırlatma yapılmış.</exception>
    Task<ReminderResultDto> SendAsync(Guid requestId, ReminderChannel channel, string fingerprint, CancellationToken cancellationToken);

    /// <summary>Elle yapılmış hatırlatmalar, yeniden eskiye.</summary>
    Task<IReadOnlyList<ReminderDto>> ListAsync(DateTime sinceUtc, CancellationToken cancellationToken);

    /// <param name="number">Bağlantı biçiminde numara; boşsa kayıtlı numara silinir.</param>
    /// <param name="version">Hiç yazılmamış numarada boş.</param>
    /// <exception cref="ConflictException">Numara bu arada değişmiş.</exception>
    Task SaveWhatsAppNumberAsync(string? number, byte[]? version, CancellationToken cancellationToken);
}

public enum ReminderChannel
{
    Email,
    WhatsApp,
}

/// <summary>Şimdi gönderilse gidecek hatırlatma, iki yolun her biri için olduğu gibi.</summary>
/// <param name="ConcernsCompany">Firmadan beklenen bir şey var mı?</param>
public sealed record ReminderPreviewDto(
    bool ConcernsCompany, ReminderEmailDto Email, ReminderWhatsAppDto WhatsApp, ReminderDto? LastReminder)
{
    public override string ToString() => nameof(ReminderPreviewDto);
}

/// <param name="Recipients">E-postayı alacak firma yetkilileri.</param>
/// <param name="HasInvitedAdmin">Davet edilmiş ama girişini yapmamış yetkili var; ona gitmez, adresin sahibi olduğu bilinmiyor.</param>
/// <param name="Fingerprint">Gönderme isteğiyle geri gelir. Hatırlatılacak bir şey ya da alıcı yoksa boş.</param>
public sealed record ReminderEmailDto(
    string Text, IReadOnlyList<ReminderRecipientDto> Recipients, bool HasInvitedAdmin, string? Fingerprint)
{
    public override string ToString() => nameof(ReminderEmailDto);
}

/// <param name="Text">E-postanın metni, uzunsa kısaltılmış. Numara yazılmamışsa boş.</param>
/// <param name="Omitted">Metne sığmayan belge sayısı.</param>
/// <param name="Number">Yazılmamışsa boş.</param>
/// <param name="Version">Numarayı düzelten istek geri gönderir.</param>
/// <param name="Fingerprint">Gönderme isteğiyle geri gelir. Hatırlatılacak bir şey ya da numara yoksa boş.</param>
public sealed record ReminderWhatsAppDto(string? Text, int Omitted, string? Number, byte[]? Version, string? Fingerprint)
{
    public override string ToString() => nameof(ReminderWhatsAppDto);
}

public sealed record ReminderRecipientDto(string Name, string Email)
{
    public override string ToString() => nameof(ReminderRecipientDto);
}

/// <param name="WhatsAppLink">
/// Metni yazılı bağlantı. E-postada ve yinelenen gönderimde görülenden başka bir metin çıkacaksa boş.
/// </param>
public sealed record ReminderResultDto(ReminderDto Reminder, string? WhatsAppLink)
{
    public override string ToString() => nameof(ReminderResultDto);
}
