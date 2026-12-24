namespace Ekipzen.Api.Hosting;

public static class WebSecurity
{
    private const int HttpsPort = 443;

    /// <summary>
    /// Sayfalar yalnız bu adresteki dosyaları yükler ve yalnız bu adrese istek atar. Oturum tarayıcıda
    /// durduğu için sayfaya sızan yabancı bir betiğin çalışamaması ve veri gönderememesi gerekir.
    /// </summary>
    private const string ContentPolicy =
        "default-src 'none'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self'; "
        + "connect-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'";

    public static void AddWebSecurity(this WebApplicationBuilder builder) =>
        builder.Services.AddHttpsRedirection(options =>
        {
            options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
            if (!builder.Environment.IsDevelopment())
            {
                options.HttpsPort = HttpsPort;
            }
        });

    /// <remarks>
    /// IIS süreç içinde çalışırken şemayı ve istemci adresini kendisi verir; istemcinin
    /// yazabildiği X-Forwarded-* başlıklarına bu yüzden bakılmaz.
    /// </remarks>
    public static void UseWebSecurity(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.Use((context, next) =>
        {
            // Hata yakalayıcı yanıtı baştan yazar; başlıklar en son eklenirse onda da kalır.
            context.Response.OnStarting(() =>
            {
                AddHeaders(context);
                return Task.CompletedTask;
            });
            return next();
        });
    }

    private static void AddHeaders(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers.ContentSecurityPolicy = ContentPolicy;
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            // Yanıtlar oturum token'ı ve kişisel veri taşır.
            headers.CacheControl = "no-store";
        }
    }
}
