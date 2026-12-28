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
        if (TenantRoute.AreaOf(context.GetEndpoint()) is not { } area)
        {
            await next(context);
            return;
        }

        var tenantId = Convert.ToInt32(
            context.Request.RouteValues[TenantRoute.IdParameter], CultureInfo.InvariantCulture);
        await gate.EnterAsync(user.RequiredSession, tenantId, area, context.RequestAborted);

        try
        {
            await next(context);
        }
        catch (Exception ex) when (TenantDatabase.IsConnectionLoss(ex))
        {
            // Kapı firmayı açık bulmuştu; veritabanı o andan sonra kapandı. Yanıt, baştan kapalı olanla aynıdır.
            throw new TenantUnavailableException(tenantId, "veritabanı bağlantısı istek sürerken koptu", ex);
        }
    }
}
