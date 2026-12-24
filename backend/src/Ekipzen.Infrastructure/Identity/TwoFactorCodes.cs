using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// Doğrulama kodunun denetimi. Kodu Identity doğrular; burası bir kodun ikinci kez kullanılmasını ve
/// art arda denenmesini engeller.
/// </summary>
/// <remarks>Kişi satırını kilitlemiş bir işlemin içinde çağrılır, yoksa aynı kod iki isteğe birden yarardı.</remarks>
public sealed class TwoFactorCodes(
    PlatformDbContext db,
    UserManager<PlatformUser> users,
    TimeProvider clock,
    ILogger<TwoFactorCodes> logger)
{
    private const int MaxFailures = 5;

    /// <summary>
    /// Paroladan uzun: bu kilide yalnız parolayı bilen biri yol açabilir ve altı hane, uzun parolanın
    /// tersine deneyerek bulunabilir.
    /// </summary>
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);

    /// <summary>Identity bir kodu saat farkı payıyla en çok iki buçuk dakika kabul eder.</summary>
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    /// <summary>Girişteki kod. Hatalı deneme sayılır; çağıran, sonuç ne olursa olsun işlemi kaydetmelidir.</summary>
    public async Task<bool> TryLogInAsync(PlatformUser user, string code, CancellationToken cancellationToken)
    {
        // Kilitliyken gelen denemeler sayılmaz, yoksa kilit süresiz uzatılabilirdi.
        var now = clock.GetUtcNow();
        if (user.TwoFactorLockoutEnd > now)
        {
            return false;
        }

        var accepted = await TryUseAsync(user, code, cancellationToken);
        user.TwoFactorFailedCount = accepted ? 0 : user.TwoFactorFailedCount + 1;
        user.TwoFactorLockoutEnd = null;
        if (user.TwoFactorFailedCount >= MaxFailures)
        {
            user.TwoFactorFailedCount = 0;
            user.TwoFactorLockoutEnd = now + Lockout;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (!accepted)
        {
            logger.LogWarning("Hatalı doğrulama kodu. Kişi={UserId}", user.Id);
        }

        return accepted;
    }

    /// <summary>Kod doğruysa ve daha önce kullanılmadıysa kullanılmış sayar.</summary>
    public async Task<bool> TryUseAsync(PlatformUser user, string code, CancellationToken cancellationToken)
    {
        if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            return false;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var oldest = now - CodeLifetime;
        var used = db.UsedTwoFactorCodes.Where(c => c.UserId == user.Id);
        await used.Where(c => c.UsedAtUtc <= oldest).ExecuteDeleteAsync(cancellationToken);
        if (await used.AnyAsync(c => c.Code == code, cancellationToken))
        {
            return false;
        }

        db.UsedTwoFactorCodes.Add(new UsedTwoFactorCode { UserId = user.Id, Code = code, UsedAtUtc = now });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
