using System.Text.Json.Serialization;
using Ekipzen.Api.Hosting;
using Ekipzen.Api.Middleware;
using Ekipzen.Api.Services;
using Ekipzen.Application;
using Ekipzen.Application.Common;
using Ekipzen.Infrastructure;
using Ekipzen.Infrastructure.Platform;
using Microsoft.AspNetCore.Authorization;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    if (!builder.Environment.IsDevelopment())
    {
        ProductionConfiguration.EnsureValid(builder.Configuration, builder.Environment.ContentRootPath);
    }

    // Açılış logger'ı süreçte tektir; testler aynı süreçte birden çok uygulama açar.
    builder.Host.UseSerilog(
        (context, services, configuration) => configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .WriteTo.Console(),
        preserveStaticLogger: true);

    builder.AddPersistentKeys();
    builder.AddDocumentStorage();
    builder.AddWebSecurity();
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddOperatorKey(builder.Configuration);
    builder.Services.AddAuthRateLimit(builder.Configuration);
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, CurrentUser>();

    // Yetki belirtmeyi unutan yeni bir uç herkese açık değil, kapalı doğar.
    builder.Services.AddAuthorizationBuilder()
        .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddControllers().AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    builder.Services.AddHealthChecks().AddDbContextCheck<PlatformDbContext>();

    var app = builder.Build();

    // Günlük en dışta: istisna yanıta çevrildikten sonraki gerçek durum kodunu yazar.
    app.UseSerilogRequestLogging(options => options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
    app.UseExceptionHandler();
    if (app.Environment.IsDevelopment())
    {
        // Güvenlik başlıklarından önce: Swagger sayfası gömülü betik kullanır.
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseWebSecurity();
    app.UseWebPages();
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseMiddleware<TenantAccessMiddleware>();

    app.MapControllers();
    app.MapHealthChecks("/health").AllowAnonymous();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Uygulama başlatılamadı.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

/// <summary>Entegrasyon testlerinin <c>WebApplicationFactory&lt;Program&gt;</c> erişimi için.</summary>
public partial class Program;
