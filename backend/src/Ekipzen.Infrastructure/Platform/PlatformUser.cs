using Microsoft.AspNetCore.Identity;

namespace Ekipzen.Infrastructure.Platform;

/// <summary>
/// Kişinin tek hesabı. Firma ve rol burada değil, erişim kaydındadır
/// (<see cref="Ekipzen.Domain.Platform.TenantAccess"/>).
/// </summary>
public sealed class PlatformUser : IdentityUser
{
    public required string DisplayName { get; set; }
}
