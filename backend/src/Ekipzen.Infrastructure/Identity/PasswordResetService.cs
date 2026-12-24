using Ekipzen.Application.Features.Auth;
using Ekipzen.Infrastructure.Platform;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Identity;

public sealed class PasswordResetService(
    PlatformDbContext db,
    UserManager<PlatformUser> users,
    SessionStore sessions,
    PasswordResetMailer mailer,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    public void Request(string email) => mailer.Enqueue(email.Trim());

    public async Task ResetAsync(string email, string token, string newPassword, CancellationToken cancellationToken)
    {
        // Kilitten önce de bakılır: geçersiz token, hesap olsa da olmasa da aynı kısa yoldan döner.
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !await IsValidAsync(user, token))
        {
            throw InvalidLink();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAsync(user, cancellationToken);
        if (!await IsValidAsync(user, token))
        {
            throw InvalidLink();
        }

        // Parolasını unutan kişi çoğu kez hesabını da kilitlemiştir. Kod denemelerinin kilidi durur.
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        (await users.ResetPasswordAsync(user, token, newPassword))
            .ThrowIfFailed(nameof(ResetPasswordCommand.NewPassword));

        await sessions.EndAllAsync(user.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Parola e-posta bağlantısıyla sıfırlandı. Kişi={UserId}", user.Id);
    }

    private Task<bool> IsValidAsync(PlatformUser user, string token) => users.VerifyUserTokenAsync(
        user, PasswordResetTokenProvider.ProviderName, UserManager<PlatformUser>.ResetPasswordTokenPurpose, token);

    private static ValidationException InvalidLink() => new([new ValidationFailure(
        nameof(ResetPasswordCommand.Token), "Sıfırlama bağlantısı geçersiz ya da süresi dolmuş.")]);
}
