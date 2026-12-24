using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Ekipzen.Api.Hosting;

/// <summary>
/// Firmayı kuran operatörün anahtarı. Kullanıcı oturumundan ayrıdır: hiçbir firma ya da müşavir
/// hesabı, yetkisi ne olursa olsun, firma kuramaz.
/// </summary>
public static class OperatorKey
{
    public const string Scheme = "OperatorKey";

    public const string HeaderName = "X-Operator-Key";

    public const string SettingName = "Operator:Key";

    public const int MinimumLength = 32;

    public static void AddOperatorKey(this IServiceCollection services, IConfiguration configuration) =>
        services.AddAuthentication()
            .AddScheme<OperatorKeyOptions, OperatorKeyHandler>(
                Scheme, options => options.Key = configuration[SettingName]);
}

public sealed class OperatorKeyOptions : AuthenticationSchemeOptions
{
    /// <summary>Boşsa hiçbir anahtar kabul edilmez.</summary>
    public string? Key { get; set; }
}

public sealed class OperatorKeyHandler(
    IOptionsMonitor<OperatorKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<OperatorKeyOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(OperatorKey.HeaderName, out var provided))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (string.IsNullOrEmpty(Options.Key) || !SameKey(provided.ToString(), Options.Key))
        {
            return Task.FromResult(AuthenticateResult.Fail("Operatör anahtarı geçersiz."));
        }

        var identity = new ClaimsIdentity(Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }

    /// <summary>Süre, kaç karakterin tuttuğunu ele vermesin diye özetler sabit sürede karşılaştırılır.</summary>
    private static bool SameKey(string provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)), SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
