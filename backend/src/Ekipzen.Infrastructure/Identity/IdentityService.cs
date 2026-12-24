using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Infrastructure.Platform;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;

namespace Ekipzen.Infrastructure.Identity;

public sealed class IdentityService(
    PlatformDbContext db,
    UserManager<PlatformUser> users,
    PasswordVerifier passwords,
    SessionStore sessions,
    AccessTokenIssuer accessTokens) : IIdentityService
{
    /// <summary>
    /// Yanlış parola, olmayan hesap ve kilitli hesap aynı mesajı alır. Farklı mesaj, dışarıdan
    /// birinin hangi e-postaların kayıtlı olduğunu öğrenmesine yeterdi.
    /// </summary>
    private const string LoginFailed =
        "E-posta ya da parola hatalı. Üst üste hatalı denemede hesap birkaç dakika kilitlenir.";

    private const string SessionEnded = "Oturum sona erdi, yeniden giriş yapın.";

    public async Task<AuthResponse> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());

        // Parola denetimiyle oturumun açılması tek işlemdir; araya parola değişimi giremez.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var refreshToken = await passwords.VerifyAsync(user, password, cancellationToken)
            ? await sessions.StartAsync(user!.Id, cancellationToken)
            : null;

        // Başarısızda da kaydedilir, yoksa hatalı deneme sayacı geri alınırdı.
        await transaction.CommitAsync(cancellationToken);

        return refreshToken is null
            ? throw new UnauthorizedException(LoginFailed)
            : Respond(user!, refreshToken);
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (await sessions.RotateAsync(refreshToken, cancellationToken) is not { } rotated
            || await users.FindByIdAsync(rotated.UserId) is not { } user)
        {
            throw new UnauthorizedException(SessionEnded);
        }

        return Respond(user, rotated.RefreshToken);
    }

    public Task LogoutAsync(string refreshToken, CancellationToken cancellationToken) =>
        sessions.EndAsync(refreshToken, cancellationToken);

    public async Task<AuthResponse> ChangePasswordAsync(
        string userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        // Yeni parola yazılıp eski oturumlar açık kalmasın diye ikisi tek işlemdir.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var user = await users.FindByIdAsync(userId) ?? throw new UnauthorizedException(SessionEnded);
        if (!await passwords.VerifyAsync(user, currentPassword, cancellationToken))
        {
            // Hatalı deneme sayacı geri alınmasın.
            await transaction.CommitAsync(cancellationToken);
            throw new ValidationException([new ValidationFailure(
                nameof(ChangePasswordCommand.CurrentPassword),
                "Mevcut parola hatalı. Üst üste hatalı denemede hesap birkaç dakika kilitlenir.")]);
        }

        // Denetim sayacı doğrudan SQL'le sıfırladı; bellekteki eski değer geri yazılmasın.
        await db.Entry(user).ReloadAsync(cancellationToken);
        (await users.ChangePasswordAsync(user, currentPassword, newPassword))
            .ThrowIfFailed(nameof(ChangePasswordCommand.NewPassword));

        await sessions.EndAllAsync(userId, cancellationToken);
        var refreshToken = await sessions.StartAsync(userId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Respond(user, refreshToken);
    }

    public async Task<UserDto?> FindUserAsync(string userId, CancellationToken cancellationToken) =>
        await users.FindByIdAsync(userId) is { } user ? ToDto(user) : null;

    private AuthResponse Respond(PlatformUser user, string refreshToken)
    {
        var (accessToken, expiresAtUtc) = accessTokens.Issue(user.Id);
        return new AuthResponse(accessToken, expiresAtUtc, refreshToken, ToDto(user));
    }

    private static UserDto ToDto(PlatformUser user) => new(user.Id, user.DisplayName, user.Email!);
}
