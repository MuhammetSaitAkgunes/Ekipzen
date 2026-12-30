using Ekipzen.Application.Common.Email;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Ekipzen.Infrastructure.Email;

/// <summary>Kuyruk ve yeniden deneme yok: hata çağırana yükselir, davet yeniden gönderilebilir.</summary>
public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    /// <exception cref="EmailNotSentException">İleti sunucuya hiç verilmedi. Öteki hatalarda gitmiş olabilir.</exception>
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient();
        using var mime = await PrepareAsync(client, message, cancellationToken);
        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    /// <summary>İletiyi vermeden önceki her şey: adres, bağlantı, giriş.</summary>
    private async Task<MimeMessage> PrepareAsync(SmtpClient client, EmailMessage message, CancellationToken cancellationToken)
    {
        var smtp = options.Value;
        var mime = new MimeMessage { Subject = message.Subject, Body = new TextPart("plain") { Text = message.Body } };
        try
        {
            mime.From.Add(new MailboxAddress(smtp.FromName, smtp.From));
            mime.To.Add(MailboxAddress.Parse(message.To));

            var security = smtp.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect;
            await client.ConnectAsync(smtp.Host, smtp.Port, security, cancellationToken);
            if (smtp.User.Length > 0)
            {
                await client.AuthenticateAsync(smtp.User, smtp.Password, cancellationToken);
            }

            return mime;
        }
        catch (Exception ex)
        {
            mime.Dispose();
            throw new EmailNotSentException(ex);
        }
    }
}
