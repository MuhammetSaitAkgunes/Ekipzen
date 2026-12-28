using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// İki adımlı girişin kimden istendiği (karar: 28.12.2026). Çalışana isteğe bağlıdır: yalnız kendi kaydına girer.
/// Kural role değil hesaba bakar: bir firmanın çalışanı başka bir firmanın yetkilisi ya da müşaviriyse aynı parola orayı
/// da korur, bu yüzden ondan her yerde istenir.
/// </summary>
public sealed class TwoFactorPolicy(PlatformDbContext platform)
{
    /// <remarks>
    /// İstisna çalışandır, gerisi kuraldır: hiç erişimi olmayan hesaptan da, ileride eklenecek bir rolden de istenir. Girişi
    /// kapatılmış çalışan istisnada kalır; ondan görecek kaydı kalmamışken kurulum istenmesin.
    /// </remarks>
    public async Task<bool> IsRequiredAsync(string userId, CancellationToken cancellationToken)
    {
        var accesses = await platform.TenantAccesses
            .Where(a => a.UserId == userId)
            .Select(a => new { a.Role, IsOpen = a.RevokedAtUtc == null })
            .Distinct()
            .ToListAsync(cancellationToken);
        return accesses.Any(a => a.IsOpen && a.Role != AccessRole.Employee)
            || !accesses.Any(a => a.Role == AccessRole.Employee);
    }
}
