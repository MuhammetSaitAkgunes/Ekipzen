using System.Threading.RateLimiting;

namespace Ekipzen.Api.Hosting;

/// <summary>
/// Kimlik uçlarında adres başına dakikalık sınır. Hesap kilidi tek hesabı korur; bu sınır çok
/// hesabı tek tek deneyeni ve parola özetiyle işlemciyi yoranı durdurur.
/// </summary>
public static class AuthRateLimit
{
    public const string Policy = "auth";

    public static IServiceCollection AddAuthRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        var permitsPerMinute = configuration.GetValue("RateLimiting:AuthPermitPerMinute", 30);

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                }));
        });
    }
}
