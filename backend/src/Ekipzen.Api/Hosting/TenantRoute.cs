namespace Ekipzen.Api.Hosting;

/// <summary>
/// Firma verisi uçlarının adresi. Firma oturumda değil burada durur: iki sekmede iki firma açan
/// müşavirin kaydı yanlış firmaya gitmez. Bu önekle başlayan her uç erişim kapısından geçer.
/// </summary>
public static class TenantRoute
{
    public const string IdParameter = "firmaId";

    public const string Prefix = "api/firmalar/{" + IdParameter + ":int}";

    public static bool Matches(Endpoint? endpoint) =>
        (endpoint as RouteEndpoint)?.RoutePattern.RawText?.TrimStart('/') is { } route
        && (route == Prefix || route.StartsWith(Prefix + "/", StringComparison.Ordinal));
}
