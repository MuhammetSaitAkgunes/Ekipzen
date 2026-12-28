using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Infrastructure.Platform;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Identity;

public sealed class IdentityService(
    PlatformDbContext db,
    UserManager<PlatformUser> users,
    PasswordVerifier passwords,
    TwoFactorCodes codes,
    TwoFactorPolicy twoFactor,
    SessionStore sessions,
    AccessTokenIssuer accessTokens,
    ILogger<IdentityService> logger) : IIdentityService
{
    internal const string SessionEnded = "Oturum sona erdi, yeniden giriş yapın.";

    /// <summary>
    /// Yanlış parola, olmayan hesap ve kilitli hesap aynı mesajı alır. Farklı mesaj, dışarıdan
    /// birinin hangi e-postaların kayıtlı olduğunu öğrenmesine yeterdi.
    /// </summary>
    private const string LoginFailed =
        "E-posta ya da parola hatalı. Üst üste hatalı denemede hesap birkaç dakika kilitlenir.";

    public async Task<AuthResponse> LoginAsync(
        string email, string password, string? code, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());

        // Parola ve kod denetimiyle oturumun açılması tek işlemdir; araya parola değişimi ya da iki
        // adımlı girişin açılması giremez.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var rejection = await passwords.VerifyAsync(user, password, cancellationToken)
            ? await CheckCodeAsync(user!, code, cancellationToken)
            : new UnauthorizedException(LoginFailed);
        var session = rejection is null ? await sessions.StartAsync(user!.Id, cancellationToken) : null;

        // Başarısızda da kaydedilir, yoksa hatalı deneme sayacı geri alınırdı.
        await transaction.CommitAsync(cancellationToken);

        return session is null ? throw rejection! : await RespondAsync(user!, session, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (await sessions.RotateAsync(refreshToken, cancellationToken) is not { } rotated
            || await users.FindByIdAsync(rotated.Session.UserId) is not { } user)
        {
            throw new UnauthorizedException(SessionEnded);
        }

        return await RespondAsync(user, rotated, cancellationToken);
    }

    public Task LogoutAsync(string refreshToken, CancellationToken cancellationToken) =>
        sessions.EndAsync(refreshToken, cancellationToken);

    public async Task<AuthResponse> ChangePasswordAsync(
        UserSession session, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        // Yeni parola yazılıp eski oturumlar açık kalmasın diye ikisi tek işlemdir.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await ConfirmPasswordAsync(
            session, currentPassword, nameof(ChangePasswordCommand.CurrentPassword), transaction, cancellationToken);

        (await users.ChangePasswordAsync(user, currentPassword, newPassword))
            .ThrowIfFailed(nameof(ChangePasswordCommand.NewPassword));

        return await ReplaceSessionsAsync(user, transaction, cancellationToken);
    }

    public async Task<AuthResponse> EnableTwoFactorAsync(
        UserSession session, string password, string code, CancellationToken cancellationToken)
    {
        // Parola yeniden istenir: ele geçmiş bir erişim token'ı, saldırganın telefonunu hesaba bağlayamamalı.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await ConfirmPasswordAsync(
            session, password, nameof(EnableTwoFactorCommand.Password), transaction, cancellationToken);

        if (user.TwoFactorEnabled)
        {
            throw new ConflictException("İki adımlı giriş zaten açık.");
        }

        if (!await codes.TryUseAsync(user, code, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(
                nameof(EnableTwoFactorCommand.Code),
                "Kod hatalı. Telefonunuzun saatinin otomatik ayarlandığından emin olup yeni kodu girin.")]);
        }

        (await users.SetTwoFactorEnabledAsync(user, true)).ThrowIfFailed(nameof(EnableTwoFactorCommand.Code));
        var response = await ReplaceSessionsAsync(user, transaction, cancellationToken);
        logger.LogInformation("İki adımlı giriş açıldı. Kişi={UserId}", user.Id);
        return response;
    }

    public async Task<UserDto?> FindUserAsync(string userId, CancellationToken cancellationToken) =>
        await users.FindByIdAsync(userId) is { } user ? await ToDtoAsync(user, cancellationToken) : null;

    /// <summary>
    /// Yalnız parola doğrulandıktan sonra çağrılır; yanıtlar bu yüzden parolayı bilmeyene bir şey
    /// söylemez. Kabul edilirse <c>null</c> döner.
    /// </summary>
    private async Task<UnauthorizedException?> CheckCodeAsync(
        PlatformUser user, string? code, CancellationToken cancellationToken)
    {
        if (!user.TwoFactorEnabled)
        {
            return null;
        }

        if (code is null)
        {
            return new UnauthorizedException(
                "Doğrulama uygulamanızdaki kodu girin.", ErrorCodes.TwoFactorRequired);
        }

        return await codes.TryLogInAsync(user, code, cancellationToken)
            ? null
            : new UnauthorizedException(
                "Kod hatalı ya da daha önce kullanılmış, yenisini bekleyin. Üst üste hatalı denemede giriş 15 dakika kapanır.",
                ErrorCodes.TwoFactorInvalid);
    }

    /// <summary>Parolayı ve oturumun hâlâ açık olduğunu doğrular, kişi satırını kilitli bırakır.</summary>
    private async Task<PlatformUser> ConfirmPasswordAsync(
        UserSession session, string password, string field, IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(session.UserId) ?? throw new UnauthorizedException(SessionEnded);
        if (!await passwords.VerifyAsync(user, password, cancellationToken))
        {
            // Hatalı deneme sayacı geri alınmasın.
            await transaction.CommitAsync(cancellationToken);
            throw new ValidationException([new ValidationFailure(
                field, "Mevcut parola hatalı. Üst üste hatalı denemede hesap birkaç dakika kilitlenir.")]);
        }

        // Yeni oturumu yalnız açık bir oturum isteyebilir; token'ın süresinin dolmamış olması yetmez.
        return await sessions.IsOpenAsync(session, cancellationToken)
            ? user
            : throw new UnauthorizedException(SessionEnded);
    }

    private async Task<AuthResponse> ReplaceSessionsAsync(
        PlatformUser user, IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        await sessions.EndAllAsync(user.Id, cancellationToken);
        var session = await sessions.StartAsync(user.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await RespondAsync(user, session, cancellationToken);
    }

    private async Task<AuthResponse> RespondAsync(
        PlatformUser user, OpenedSession session, CancellationToken cancellationToken)
    {
        var (accessToken, expiresAtUtc) = accessTokens.Issue(session.Session);
        return new AuthResponse(accessToken, expiresAtUtc, session.RefreshToken, await ToDtoAsync(user, cancellationToken));
    }

    private async Task<UserDto> ToDtoAsync(PlatformUser user, CancellationToken cancellationToken) => new(
        user.Id, user.DisplayName, user.Email!, user.TwoFactorEnabled,
        await twoFactor.IsRequiredAsync(user.Id, cancellationToken));
}
