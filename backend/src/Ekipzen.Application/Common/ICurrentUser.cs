namespace Ekipzen.Application.Common;

/// <summary>İsteği yapan kişi ve oturumu. Firma ve rol oturumdan okunmaz.</summary>
public interface ICurrentUser
{
    /// <summary>Oturum yoksa <see cref="Exceptions.UnauthorizedException"/> fırlatır.</summary>
    string RequiredUserId { get; }

    /// <summary>
    /// Token'daki oturum. Token süresi dolana kadar geçerli görünür; oturumun hâlâ açık olduğunu
    /// kullanan yer veritabanından denetler.
    /// </summary>
    UserSession RequiredSession { get; }
}

public sealed record UserSession(string UserId, Guid SessionId);
