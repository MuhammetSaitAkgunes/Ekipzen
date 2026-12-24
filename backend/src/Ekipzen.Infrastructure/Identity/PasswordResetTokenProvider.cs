using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>Parola sıfırlama token'ı. Davetten ayrı durur, çünkü süresi ondan çok daha kısadır.</summary>
public sealed class PasswordResetTokenProvider(
    IDataProtectionProvider dataProtection,
    IOptions<PasswordResetTokenOptions> options,
    ILogger<DataProtectorTokenProvider<PlatformUser>> logger)
    : DataProtectorTokenProvider<PlatformUser>(dataProtection, options, logger)
{
    public const string ProviderName = "PasswordReset";
}

public sealed class PasswordResetTokenOptions : DataProtectionTokenProviderOptions
{
    public PasswordResetTokenOptions()
    {
        Name = PasswordResetTokenProvider.ProviderName;

        // Davetin tersine kişi bunu o an ister ve hesabın içinde veri vardır.
        TokenLifespan = TimeSpan.FromHours(1);
    }
}
