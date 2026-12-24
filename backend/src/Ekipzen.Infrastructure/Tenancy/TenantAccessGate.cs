using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Bir isteğin firmaya bağlanmasının tek yolu. Erişim kaydı önbelleğe alınmaz: kapatılan erişim
/// bir sonraki istekte geçersizdir.
/// </summary>
public sealed class TenantAccessGate(
    PlatformDbContext platform,
    TenantSelector selector,
    CurrentAccess current,
    ILogger<TenantAccessGate> logger)
{
    public async Task EnterAsync(string userId, int tenantId, CancellationToken cancellationToken)
    {
        var access = await platform.TenantAccesses
            .Where(a => a.UserId == userId && a.TenantId == tenantId && a.RevokedAtUtc == null)
            .Join(platform.Tenants, a => a.TenantId, t => t.Id, (a, t) => new { t.Name, a.Role })
            .FirstOrDefaultAsync(cancellationToken);
        if (access is null)
        {
            logger.LogWarning("Firmaya erişim reddedildi. Firma={TenantId} Kişi={UserId}", tenantId, userId);

            // Firma yoksa da aynı yanıt: numara deneyen biri hangi firmaların kayıtlı olduğunu öğrenmesin.
            throw new NotFoundException("Firma bulunamadı.");
        }

        // Erişim denetiminden sonra: firmanın kapalı olduğunu yalnız erişimi olan kişi görür.
        await selector.SelectAsync(tenantId, cancellationToken);
        current.Enter(access.Name, access.Role);
    }
}
