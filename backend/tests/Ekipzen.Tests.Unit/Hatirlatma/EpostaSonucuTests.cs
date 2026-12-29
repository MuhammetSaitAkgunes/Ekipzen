using System.Net;
using System.Net.Sockets;
using Ekipzen.Application.Common.Email;
using Ekipzen.Infrastructure.Email;
using FluentAssertions;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;

namespace Ekipzen.Tests.Unit.Hatirlatma;

/// <summary>"Gönderilemedi" denen ileti kesin gitmemiştir; sunucunun almış olabileceği ileti öyle sayılmaz.</summary>
public sealed class EpostaSonucuTests
{
    [Fact]
    public void AcikRet_KesinGitmemistir()
    {
        SmtpFailures.IsRefusal(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, "ret")).Should().BeTrue();
        SmtpFailures.IsRefusal(new ServiceNotAuthenticatedException()).Should().BeTrue("sunucu giriş isteyip iletiyi almadı");
        SmtpFailures.IsRefusal(new EmailNotSentException(new TaskCanceledException())).Should().BeTrue("süre bağlanırken doldu");
        SmtpFailures.CauseOf(new EmailNotSentException(new TaskCanceledException())).Should().Be<TaskCanceledException>();
    }

    [Fact]
    public void YaridaKopanYaDaSuresiDolan_Bilinmez()
    {
        foreach (var hata in new Exception[] { new SmtpProtocolException(), new IOException(), new TaskCanceledException(), new InvalidOperationException() })
        {
            SmtpFailures.IsRefusal(hata).Should().BeFalse(hata.GetType().Name);
        }
    }

    /// <summary>Gerçek göndericiyle: dinleyeni olmayan kapıya bağlanılamaz, okunamayan adres sunucuya hiç gitmez.</summary>
    [Theory]
    [InlineData("ayse@ornek.test")]
    [InlineData("adres değil <")]
    public async Task KurulamayanBaglanti_KesinGitmemistir(string adres)
    {
        using var kapi = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        kapi.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var gonderici = new SmtpEmailSender(Options.Create(new SmtpOptions
        {
            Host = "127.0.0.1", Port = ((IPEndPoint)kapi.LocalEndPoint!).Port, From = "ekipzen@ornek.test",
        }));

        var gonder = () => gonderici.SendAsync(new EmailMessage(adres, "Konu", "Metin"), CancellationToken.None);

        SmtpFailures.IsRefusal((await gonder.Should().ThrowAsync<Exception>()).Which).Should().BeTrue();
    }
}
