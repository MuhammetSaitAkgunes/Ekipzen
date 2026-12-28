using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Auth;

/// <param name="EmailSent">Kişinin parolalı hesabı zaten varsa <c>false</c>: davete gerek yoktur.</param>
public sealed record InvitationResult(string UserId, bool EmailSent);

/// <summary>
/// Hesap açmanın tek yolu. Self-servis kayıt ve daveti gönderen bir HTTP ucu yoktur;
/// firma kurulumu ve erişim açma bu servisi çağırır.
/// </summary>
public interface IInvitationService
{
    /// <summary>
    /// Hesabı yoksa parolasız açar ve davet gönderir. Tekrar çağrılabilir: e-posta kaybolduysa
    /// ya da gönderim yarıda kaldıysa yeni davet üretir.
    /// </summary>
    /// <exception cref="ConflictException">Aynı adrese o anda başka bir istek hesap açtı.</exception>
    Task<InvitationResult> InviteAsync(
        string name, string email, string companyName, CancellationToken cancellationToken);

    Task AcceptAsync(string email, string token, string password, CancellationToken cancellationToken);
}
