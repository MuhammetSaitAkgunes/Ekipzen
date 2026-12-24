using Microsoft.Extensions.Configuration;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>E-postayla giden, hesaba tek kullanımlık giriş veren bağlantılar.</summary>
internal static class AccountLink
{
    /// <summary>
    /// Token "?" yerine "#" ardında: tarayıcı bu kısmı sunucuya göndermez, erişim günlüğüne düşmez.
    /// </summary>
    public static string Create(IConfiguration configuration, string page, string email, string token) =>
        $"{configuration["App:BaseUrl"]!.TrimEnd('/')}/{page}"
        + $"#email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
}
