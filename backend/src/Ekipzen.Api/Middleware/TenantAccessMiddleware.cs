using System.Globalization;
using Ekipzen.Api.Hosting;
using Ekipzen.Application.Common;
using Ekipzen.Infrastructure.Tenancy;

namespace Ekipzen.Api.Middleware;

/// <summary>
/// Erişim kapısının HTTP ayağı. Ucun yetki özniteliğine değil adresine bakar; yanlışlıkla herkese
/// açılmış bir firma ucu da oturum ve erişim ister.
/// </summary>
public sealed class TenantAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ICurrentUser user, TenantAccessGate gate)
    {
        if (TenantRoute.Matches(context.GetEndpoint()))
        {
            var tenantId = Convert.ToInt32(
                context.Request.RouteValues[TenantRoute.IdParameter], CultureInfo.InvariantCulture);
            await gate.EnterAsync(user.RequiredSession, tenantId, context.RequestAborted);
        }

        await next(context);
    }
}
