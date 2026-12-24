using System.Security.Claims;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Api.Services;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string RequiredUserId =>
        accessor.HttpContext?.User.FindFirstValue("sub")
        ?? throw new UnauthorizedException("Oturum bulunamadı.");
}
