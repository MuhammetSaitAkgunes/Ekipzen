using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// Davet token'ı. Parola sıfırlama token'ından ayrı bir amaca bağlıdır; davet bağlantısı
/// parolası olan bir hesabı ele geçirmekte kullanılamaz.
/// </summary>
public sealed class InvitationTokenProvider(
    IDataProtectionProvider dataProtection,
    IOptions<InvitationTokenOptions> options,
    ILogger<DataProtectorTokenProvider<PlatformUser>> logger)
    : DataProtectorTokenProvider<PlatformUser>(dataProtection, options, logger)
{
    public const string ProviderName = "Invitation";

    public const string Purpose = "AcceptInvitation";
}

public sealed class InvitationTokenOptions : DataProtectionTokenProviderOptions
{
    public InvitationTokenOptions()
    {
        Name = InvitationTokenProvider.ProviderName;

        // Identity'nin varsayılanı bir gün; cuma gönderilen davet pazartesi açılabilmeli.
        TokenLifespan = TimeSpan.FromDays(7);
    }
}
