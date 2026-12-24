using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Infrastructure.Identity;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Bir isteğin firmaya bağlanmasının tek yolu. Oturum, iki adımlı giriş ve erişim kaydı önbelleğe
/// alınmaz: kapatılan oturum ya da erişim bir sonraki istekte geçersizdir.
/// </summary>
public sealed class TenantAccessGate(
    PlatformDbContext platform,
    SessionStore sessions,
    TenantSelector selector,
    CurrentAccess current,
    ILogger<TenantAccessGate> logger)
{
    public async Task EnterAsync(UserSession session, int tenantId, CancellationToken cancellationToken)
    {
        await RequireTwoFactorAsync(session, cancellationToken);

        var userId = session.UserId;
        var access = await OpenAccesses(userId).FirstOrDefaultAsync(c => c.Id == tenantId, cancellationToken);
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

    /// <summary>Kişinin girebildiği firmalar. Hiçbirine bağlanmaz; her biri yine <see cref="EnterAsync"/> ister.</summary>
    public async Task<IReadOnlyList<AccessibleCompany>> ListOpenAsync(
        UserSession session, CancellationToken cancellationToken)
    {
        await RequireTwoFactorAsync(session, cancellationToken);
        return await OpenAccesses(session.UserId).ToListAsync(cancellationToken);
    }

    private IQueryable<AccessibleCompany> OpenAccesses(string userId) =>
        platform.TenantAccesses
            .Where(a => a.UserId == userId && a.RevokedAtUtc == null)
            .Join(
                platform.Tenants,
                a => a.TenantId,
                t => t.Id,
                (a, t) => new AccessibleCompany { Id = t.Id, Name = t.Name, Role = a.Role });

    /// <summary>
    /// İki adımlı giriş açıldığında ve sıfırlandığında kişinin bütün oturumları kapanır. Bu yüzden iki
    /// koşul birlikte aranır: girişi açık bir hesabın açık oturumu, kodla girilmiş oturumdur.
    /// </summary>
    private async Task RequireTwoFactorAsync(UserSession session, CancellationToken cancellationToken)
    {
        // Oturum en son okunur: iki adımlı giriş açılınca eski oturumlar kapandığı için, ondan sonra açık
        // görülen oturum kodla girilmiştir. İki okuma tek sorguda birleştirilirse bu sıra garanti olmaz.
        var twoFactorEnabled = await platform.Users.AnyAsync(
            u => u.Id == session.UserId && u.TwoFactorEnabled, cancellationToken);
        if (!await sessions.IsOpenAsync(session, cancellationToken))
        {
            throw new UnauthorizedException("Oturum sona erdi, yeniden giriş yapın.");
        }

        if (!twoFactorEnabled)
        {
            throw new ForbiddenException(
                "Firma verisine ulaşmak için önce iki adımlı girişi kurun.", ErrorCodes.TwoFactorSetupRequired);
        }
    }
}
