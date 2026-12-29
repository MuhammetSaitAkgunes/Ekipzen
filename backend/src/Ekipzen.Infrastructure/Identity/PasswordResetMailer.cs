using System.Threading.Channels;
using Ekipzen.Application.Common.Email;
using Ekipzen.Infrastructure.Email;
using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// Sıfırlama bağlantılarını istekten sonra gönderir. Hesap araması ve gönderim isteğin içinde
/// olsaydı, yanıtın süresi adresin kayıtlı olup olmadığını söylerdi.
/// </summary>
/// <remarks>Sıra bellektedir: uygulama o an durursa bağlantı gitmez, kişi yeniden ister.</remarks>
public sealed class PasswordResetMailer(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<PasswordResetMailer> logger) : BackgroundService
{
    private const int Capacity = 200;

    /// <summary>Bir başkasının posta kutusu bu uçla doldurulamasın.</summary>
    private static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(5);

    private readonly Channel<string> _requests = Channel.CreateBounded<string>(
        new BoundedChannelOptions(Capacity) { SingleReader = true });

    /// <summary>Kişi numarasıyla tutulur; olmayan adresler listeyi büyütemez.</summary>
    private readonly Dictionary<string, DateTimeOffset> _lastSent = [];

    public void Enqueue(string emailAddress)
    {
        if (!_requests.Writer.TryWrite(emailAddress))
        {
            logger.LogWarning("Parola sıfırlama sırası dolu, istek alınmadı.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var emailAddress in _requests.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await SendAsync(emailAddress, stoppingToken);
            }
            catch (EmailNotSentException) when (stoppingToken.IsCancellationRequested)
            {
                // Uygulama kapanıyor; yarıda kalan bağlantı hata değildir.
                return;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Yalnız hatanın türü yazılır: e-posta sunucusunun mesajı alıcının adresini taşıyabilir.
                logger.LogError("Parola sıfırlama e-postası gönderilemedi. Hata={ErrorType}", SmtpFailures.CauseOf(ex).Name);
            }
        }
    }

    private async Task SendAsync(string emailAddress, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();

        // Parolasını hiç belirlememiş kişinin yolu davettir, sıfırlama onun yerine geçmez.
        if (await users.FindByEmailAsync(emailAddress) is not { PasswordHash: not null } user || IsTooSoon(user.Id))
        {
            return;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        await scope.ServiceProvider.GetRequiredService<IEmailSender>().SendAsync(Compose(user, token), cancellationToken);
        _lastSent[user.Id] = clock.GetUtcNow();
        logger.LogInformation("Parola sıfırlama bağlantısı gönderildi. Kişi={UserId}", user.Id);
    }

    private bool IsTooSoon(string userId) =>
        _lastSent.TryGetValue(userId, out var last) && clock.GetUtcNow() - last < MinimumInterval;

    private EmailMessage Compose(PlatformUser user, string token) => new(
        user.Email!,
        "Ekipzen parola sıfırlama",
        $"""
         Merhaba {user.DisplayName},

         Ekipzen parolanızı yenilemek için bağlantıyı açın:
         {AccountLink.Create(configuration, "parola-sifirla", user.Email!, token)}

         Bağlantı 1 saat geçerlidir ve bir kez kullanılır. Bunu siz istemediyseniz bir şey yapmanız
         gerekmez, parolanız değişmez.
         """);
}
