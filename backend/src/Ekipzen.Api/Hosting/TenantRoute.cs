using Ekipzen.Domain.Platform;

namespace Ekipzen.Api.Hosting;

/// <summary>
/// Firma verisi uçlarının adresi. Firma oturumda değil burada durur: iki sekmede iki firma açan
/// müşavirin kaydı yanlış firmaya gitmez. Bu önekle başlayan her uç erişim kapısından geçer.
/// </summary>
public static class TenantRoute
{
    public const string IdParameter = "firmaId";

    /// <summary>Kişinin girebildiği firmalar. Tek bir firmaya bağlanmadığı için kapının öneki dışındadır.</summary>
    public const string List = "api/firmalar";

    public const string Prefix = List + "/{" + IdParameter + ":int}";

    /// <summary>
    /// Çalışanın kendi uçları. Çalışan yalnız bu önekle başlayan uçlara girer, firma yetkilisi ve müşavir ise yalnız
    /// ötekilere: başka bir adrese yazılan yeni uç çalışana kendiliğinden kapalıdır.
    /// </summary>
    public const string SelfPrefix = Prefix + "/ben";

    /// <summary>Ucun firma alanı; firma ucu değilse <c>null</c>.</summary>
    public static AccessArea? AreaOf(Endpoint? endpoint) =>
        (endpoint as RouteEndpoint)?.RoutePattern.RawText?.TrimStart('/') switch
        {
            { } route when IsUnder(route, SelfPrefix) => AccessArea.Self,
            { } route when IsUnder(route, Prefix) => AccessArea.Company,
            _ => null,
        };

    private static bool IsUnder(string route, string prefix) =>
        route == prefix || route.StartsWith(prefix + "/", StringComparison.Ordinal);
}
