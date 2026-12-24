using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Platform;

/// <summary>
/// Doğrulama uygulamasının anahtarını şifreli saklar. Anahtar özetlenemez, kodu hesaplamak için aslı
/// gerekir; veritabanını ya da yedeğini okuyan biri kod üretememeli.
/// </summary>
public sealed class PlatformUserStore(
    PlatformDbContext db, IDataProtectionProvider dataProtection, IdentityErrorDescriber errors)
    : UserOnlyStore<PlatformUser, PlatformDbContext>(db, errors)
{
    public override Task SetAuthenticatorKeyAsync(PlatformUser user, string key, CancellationToken cancellationToken) =>
        base.SetAuthenticatorKeyAsync(user, Protector(user).Protect(key), cancellationToken);

    public override async Task<string?> GetAuthenticatorKeyAsync(PlatformUser user, CancellationToken cancellationToken) =>
        await base.GetAuthenticatorKeyAsync(user, cancellationToken) is { } stored
            ? Protector(user).Unprotect(stored)
            : null;

    /// <summary>Kişiye bağlıdır: başka bir hesabın satırına kopyalanan anahtar açılmaz.</summary>
    private IDataProtector Protector(PlatformUser user) =>
        dataProtection.CreateProtector("Ekipzen.AuthenticatorKey", user.Id);
}
