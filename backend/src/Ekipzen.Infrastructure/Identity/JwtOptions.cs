using System.ComponentModel.DataAnnotations;

namespace Ekipzen.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "Ekipzen";

    public string Audience { get; init; } = "Ekipzen";

    /// <summary>HMAC-SHA256 imza anahtarı. Depoda durmaz; ortamdan ya da user-secrets'tan gelir.</summary>
    [Required, MinLength(32)]
    public string Secret { get; init; } = string.Empty;

    /// <summary>Kısa tutulur: çıkıştan sonra elde kalan erişim token'ı en çok bu kadar yaşar.</summary>
    [Range(1, 30)]
    public int AccessTokenMinutes { get; init; } = 15;

    [Range(1, 30)]
    public int RefreshTokenDays { get; init; } = 7;

    /// <summary>Düzenli yenilense de oturum bu süre sonunda biter ve yeniden giriş ister.</summary>
    [Range(1, 90)]
    public int MaxSessionDays { get; init; } = 30;
}
