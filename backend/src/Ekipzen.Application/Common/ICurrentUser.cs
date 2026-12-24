namespace Ekipzen.Application.Common;

/// <summary>İsteği yapan kişi. Yalnız kimliği taşır; firma ve rol oturumdan okunmaz.</summary>
public interface ICurrentUser
{
    /// <summary>Oturum yoksa <see cref="Exceptions.UnauthorizedException"/> fırlatır.</summary>
    string RequiredUserId { get; }
}
