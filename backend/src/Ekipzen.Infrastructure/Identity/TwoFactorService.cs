using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Identity;

public sealed class TwoFactorService(
    PlatformDbContext db,
    UserManager<PlatformUser> users,
    SessionStore sessions,
    ILogger<TwoFactorService> logger) : ITwoFactorService
{
    private const string Issuer = "Ekipzen";

    public async Task<TwoFactorSetup> SetUpAsync(UserSession session, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockUserAsync(session.UserId, cancellationToken);
        if (!await sessions.IsOpenAsync(session, cancellationToken)
            || await users.FindByIdAsync(session.UserId) is not { } user)
        {
            throw new UnauthorizedException(IdentityService.SessionEnded);
        }

        if (user.TwoFactorEnabled)
        {
            throw new ConflictException(
                "İki adımlı giriş zaten açık. Telefonunuz değiştiyse sıfırlama için Ekipzen'e başvurun.");
        }

        // Var olan anahtar geri verilmez: önce başkası istemiş olsaydı, kişi onun da bildiği bir
        // anahtarı kurardı.
        (await users.ResetAuthenticatorKeyAsync(user)).ThrowIfFailed("Code");
        var key = await users.GetAuthenticatorKeyAsync(user);
        await transaction.CommitAsync(cancellationToken);
        return new TwoFactorSetup(key!, AuthenticatorUri(user.Email!, key!));
    }

    public async Task ResetAsync(string email, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim())
            ?? throw new NotFoundException("Bu e-postayla bir hesap yok.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAsync(user, cancellationToken);

        user.TwoFactorEnabled = false;
        user.TwoFactorFailedCount = 0;
        user.TwoFactorLockoutEnd = null;

        // Kayıp telefondaki anahtar, kimsenin bilmediği yeni bir anahtarla değişir.
        (await users.ResetAuthenticatorKeyAsync(user)).ThrowIfFailed("Email");
        await sessions.EndAllAsync(user.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogWarning("İki adımlı giriş operatör isteğiyle sıfırlandı. Kişi={UserId}", user.Id);
    }

    private static string AuthenticatorUri(string email, string key) =>
        $"otpauth://totp/{Issuer}:{Uri.EscapeDataString(email)}?secret={key}&issuer={Issuer}&digits=6";
}
