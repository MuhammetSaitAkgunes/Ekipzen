using Microsoft.AspNetCore.Identity;

namespace Ekipzen.Infrastructure.Platform;

/// <summary>
/// Kişinin tek hesabı. Firma ve rol burada değil, erişim kaydındadır
/// (<see cref="Ekipzen.Domain.Platform.TenantAccess"/>).
/// </summary>
public sealed class PlatformUser : IdentityUser
{
    public required string DisplayName { get; set; }

    /// <summary>
    /// Hatalı doğrulama kodları parolanınkinden ayrı sayılır: parolayı e-postayla sıfırlamak kod
    /// denemelerinin kilidini açmamalı.
    /// </summary>
    public int TwoFactorFailedCount { get; set; }

    public DateTimeOffset? TwoFactorLockoutEnd { get; set; }
}
