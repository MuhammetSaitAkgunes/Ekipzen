using System.Security.Claims;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Api.Services;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private const string NoSession = "Oturum bulunamadı.";

    public string RequiredUserId =>
        accessor.HttpContext?.User.FindFirstValue("sub")
        ?? throw new UnauthorizedException(NoSession);

    public UserSession RequiredSession =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue("sid"), out var sessionId)
            ? new UserSession(RequiredUserId, sessionId)
            : throw new UnauthorizedException(NoSession);
}
