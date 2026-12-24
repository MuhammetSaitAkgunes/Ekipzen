namespace Ekipzen.Api.Hosting;

public static class WebSecurity
{
    private const int HttpsPort = 443;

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

        app.Use(async (context, next) =>
        {
            context.Response.Headers.XContentTypeOptions = "nosniff";
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                // Yanıtlar oturum token'ı ve kişisel veri taşır.
                context.Response.Headers.CacheControl = "no-store";
            }

            await next();
        });
    }
}
