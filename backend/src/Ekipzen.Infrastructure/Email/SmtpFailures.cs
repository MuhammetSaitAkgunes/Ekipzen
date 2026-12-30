using Ekipzen.Application.Common.Email;
using MailKit;
using MailKit.Net.Smtp;

namespace Ekipzen.Infrastructure.Email;

public static class SmtpFailures
{
    /// <summary>
    /// İleti kesin gitmedi mi? Yalnız sunucuya hiç verilmemiş ve sunucunun açıkça reddettiği ileti böyledir. Yarıda kopan ya da
    /// süresi dolan gönderimde sunucu iletiyi almış olabilir.
    /// </summary>
    public static bool IsRefusal(Exception ex) => ex is EmailNotSentException or SmtpCommandException or ServiceNotAuthenticatedException;

    /// <summary>Günlüğe yazılacak hata türü.</summary>
    public static Type CauseOf(Exception ex) => (ex is EmailNotSentException { InnerException: { } cause } ? cause : ex).GetType();
}
