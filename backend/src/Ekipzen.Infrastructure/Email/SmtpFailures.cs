using System.Net.Sockets;
using MailKit.Net.Smtp;
using MailKit.Security;

namespace Ekipzen.Infrastructure.Email;

public static class SmtpFailures
{
    /// <summary>
    /// İleti kesin gitmedi mi? Yalnız sunucunun açık reddi ve hiç kurulamayan bağlantı böyledir. Yarıda kopan ya da süresi dolan
    /// gönderimde sunucu iletiyi almış olabilir.
    /// </summary>
    public static bool IsRefusal(Exception ex) =>
        ex is SmtpCommandException or AuthenticationException or SocketException or SslHandshakeException;
}
