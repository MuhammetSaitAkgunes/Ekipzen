using Microsoft.AspNetCore.StaticFiles;

namespace Ekipzen.Api.Hosting;

/// <summary>
/// Derlenmiş arayüzü (<c>wwwroot</c>) API ile aynı adresten sunar. Sayfa adresleri
/// (<c>/giris</c>, <c>/app/f/12</c>) tek HTML dosyasına düşer, hangi ekranın açılacağını o seçer.
/// </summary>
/// <remarks>
/// Bilerek uç değil ara katmandır: herkese açık yakalayıcı bir uç, adresi yanlış yazılmış bir API
/// isteğine de sayfa döndürebilirdi.
/// </remarks>
public static class WebPages
{
    private const string Shell = "/index.html";

    private static readonly string[] NotPages = ["/api", "/health"];

    /// <remarks>Yetkilendirmeden önce gelmeli: giriş sayfası oturumsuz açılır.</remarks>
    public static void UseWebPages(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var requested = context.Request.Path;
            if (IsPage(context))
            {
                context.Request.Path = Shell;
            }

            await next();

            // İstek günlüğü kişinin açtığı adresi yazsın.
            context.Request.Path = requested;
        });
        app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = SetCaching });
    }

    private static bool IsPage(HttpContext context) =>
        context.GetEndpoint() is null
        && (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
        && !NotPages.Any(prefix => context.Request.Path.StartsWithSegments(prefix))
        && !Path.HasExtension(context.Request.Path);

    /// <summary>
    /// <c>assets</c> altındaki dosyaların adı içeriğine göre değişir, süresiz saklanabilir. HTML her
    /// seferinde sorulur, yoksa yeni sürüm kişiye ulaşmazdı.
    /// </summary>
    private static void SetCaching(StaticFileResponseContext file) =>
        file.Context.Response.Headers.CacheControl =
            file.Context.Request.Path.StartsWithSegments("/assets")
                ? "public, max-age=31536000, immutable"
                : "no-cache";
}
