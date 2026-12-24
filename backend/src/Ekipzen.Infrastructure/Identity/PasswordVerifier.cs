using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// Parola denetimi ve kilitlenme. Sayaç Identity'nin oku-değiştir-yaz yolu yerine tek SQL
/// cümlesiyle artar; aynı anda gelen denemeler birbirinin sayımını silemez.
/// </summary>
public sealed class PasswordVerifier(
    PlatformDbContext db,
    IPasswordHasher<PlatformUser> hasher,
    IOptions<IdentityOptions> options,
    TimeProvider clock,
    ILogger<PasswordVerifier> logger)
{
    private static readonly PlatformUser Nobody = new() { DisplayName = string.Empty };
    private static string? _decoyHash;

    /// <summary>
    /// Hesap yoksa da bir parola özeti hesaplanır; yanıt süresi hesabın var olup olmadığını
    /// ele vermesin. Doğru parolada kişi satırı çağıranın işlemi bitene kadar kilitli kalır ve
    /// <paramref name="user"/> kilitten sonraki haliyle tazelenir.
    /// </summary>
    public async Task<bool> VerifyAsync(PlatformUser? user, string password, CancellationToken cancellationToken)
    {
        if (user?.PasswordHash is not { } hash)
        {
            _decoyHash ??= hasher.HashPassword(Nobody, Guid.NewGuid().ToString());
            hasher.VerifyHashedPassword(Nobody, _decoyHash, password);
            return false;
        }

        if (hasher.VerifyHashedPassword(user, hash, password) == PasswordVerificationResult.Failed)
        {
            await CountFailureAsync(user.Id, cancellationToken);
            return false;
        }

        if (!await ClearFailuresIfStillValidAsync(user.Id, hash, cancellationToken))
        {
            return false;
        }

        await db.Entry(user).ReloadAsync(cancellationToken);
        return true;
    }

    private async Task CountFailureAsync(string userId, CancellationToken cancellationToken)
    {
        var limit = options.Value.Lockout.MaxFailedAccessAttempts;
        var now = clock.GetUtcNow();
        DateTimeOffset? lockoutEnd = now + options.Value.Lockout.DefaultLockoutTimeSpan;

        // Kilitliyken gelen denemeler sayılmaz, yoksa saldırgan hesabı süresiz kilitli tutardı.
        await db.Users
            .Where(u => u.Id == userId && (u.LockoutEnd == null || u.LockoutEnd <= now))
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(u => u.LockoutEnd, u => u.AccessFailedCount + 1 >= limit ? lockoutEnd : u.LockoutEnd)
                    .SetProperty(u => u.AccessFailedCount, u => u.AccessFailedCount + 1 >= limit ? 0 : u.AccessFailedCount + 1),
                cancellationToken);

        logger.LogWarning("Hatalı parola denemesi. Kişi={UserId}", userId);
    }

    /// <summary>
    /// Kilit ve parola, sayacı sıfırlayan cümlenin içinde yeniden denetlenir; özet hesaplanırken
    /// kilitlenen ya da parolası değişen hesap geçemez.
    /// </summary>
    private async Task<bool> ClearFailuresIfStillValidAsync(
        string userId, string verifiedHash, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var updated = await db.Users
            .Where(u => u.Id == userId && u.PasswordHash == verifiedHash && (u.LockoutEnd == null || u.LockoutEnd <= now))
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(u => u.AccessFailedCount, 0)
                    .SetProperty(u => u.LockoutEnd, (DateTimeOffset?)null),
                cancellationToken);
        return updated == 1;
    }
}
