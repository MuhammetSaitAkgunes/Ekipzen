using Ekipzen.Application.Common.Email;
using Ekipzen.Domain.Platform;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Email;

/// <summary>Elle ve kendiliğinden giden hatırlatmaların ortak gönderimi: hata yükselmez, iletinin sonucu olur.</summary>
public sealed class ReminderMailer(IEmailSender email, ILogger<ReminderMailer> logger)
{
    /// <param name="userId">Alıcı. Günlüğe adresi değil bu yazılır.</param>
    /// <param name="message">Gidecek ileti.</param>
    /// <param name="limit">Yanıt vermeyen sunucu için süre.</param>
    public async Task<EmailOutcome> SendAsync(string userId, EmailMessage message, CancellationToken limit)
    {
        if (limit.IsCancellationRequested)
        {
            return EmailOutcome.Failed;
        }

        try
        {
            await email.SendAsync(message, limit);
            return EmailOutcome.Sent;
        }
        catch (Exception ex)
        {
            // Hatanın yalnız türü yazılır: e-posta sunucusunun mesajı alıcının adresini taşıyabilir.
            logger.LogError(
                "Hatırlatma gönderilemedi. Kişi={UserId} Hata={ErrorType}", userId, SmtpFailures.CauseOf(ex).Name);
            return SmtpFailures.IsRefusal(ex) ? EmailOutcome.Failed : EmailOutcome.Unknown;
        }
    }
}
