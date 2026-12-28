using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Infrastructure.Platform;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ekipzen.Infrastructure.Identity;

public sealed class InvitationService(
    UserManager<PlatformUser> users,
    IEmailSender email,
    IConfiguration configuration) : IInvitationService
{
    public async Task<InvitationResult> InviteAsync(
        string name, string emailAddress, string companyName, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim())
            ?? await CreateAsync(name.Trim(), emailAddress.Trim());

        if (user.PasswordHash is not null)
        {
            return new InvitationResult(user.Id, EmailSent: false);
        }

        var token = await users.GenerateUserTokenAsync(
            user, InvitationTokenProvider.ProviderName, InvitationTokenProvider.Purpose);
        await email.SendAsync(Compose(user, companyName, token), cancellationToken);
        return new InvitationResult(user.Id, EmailSent: true);
    }

    public async Task AcceptAsync(
        string emailAddress, string token, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is null || !await users.VerifyUserTokenAsync(
                user, InvitationTokenProvider.ProviderName, InvitationTokenProvider.Purpose, token))
        {
            throw new ValidationException([new ValidationFailure(
                nameof(AcceptInviteCommand.Token), "Davet bağlantısı geçersiz ya da süresi dolmuş.")]);
        }

        // Davet bu adrese gitti; bağlantıyı açabilen kişi adresin sahibidir.
        user.EmailConfirmed = true;

        // Parolası olan hesabı reddeder ve güvenlik damgasını değiştirir; bağlantı ikinci kez çalışmaz.
        (await users.AddPasswordAsync(user, password)).ThrowIfFailed(nameof(AcceptInviteCommand.Password));
    }

    private async Task<PlatformUser> CreateAsync(string name, string emailAddress)
    {
        var user = new PlatformUser { DisplayName = name, Email = emailAddress };

        // Giriş e-postayla yapılır. Kullanıcı adı ikinci bir kopya olmasın diye kimliktir.
        user.UserName = user.Id;
        try
        {
            var created = await users.CreateAsync(user);

            // Hesap yoktu diye buraya gelindi; Identity şimdi varlığını görüyorsa öteki istek arada açmıştır.
            if (created.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
            {
                throw OpenedMeanwhile();
            }

            created.ThrowIfFailed("Email");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            throw OpenedMeanwhile();
        }

        return user;
    }

    private static ConflictException OpenedMeanwhile() =>
        new("Bu adrese aynı anda başka bir istekle hesap açıldı. Yeniden deneyin.");

    private EmailMessage Compose(PlatformUser user, string companyName, string token)
    {
        var link = AccountLink.Create(configuration, "davet", user.Email!, token);

        return new EmailMessage(
            user.Email!,
            "Ekipzen hesap daveti",
            $"""
             Merhaba {user.DisplayName},

             {companyName} için Ekipzen hesabınız açıldı. Parolanızı belirlemek için bağlantıyı açın:
             {link}

             Bağlantı 7 gün geçerlidir. Bu daveti beklemiyorsanız bir şey yapmanız gerekmez.
             """);
    }
}
