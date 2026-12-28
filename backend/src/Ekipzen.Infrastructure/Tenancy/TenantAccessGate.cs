using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Identity;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Bir isteğin firmaya bağlanmasının tek yolu. Firmanın verisi ile çalışanın kendi kaydı ayrı alanlardır; adres hangisini
/// istiyorsa o alanın erişim kaydı aranır. Oturum, iki adımlı giriş ve erişim kaydı önbelleğe
/// alınmaz: kapatılan oturum ya da erişim bir sonraki istekte geçersizdir.
/// </summary>
public sealed class TenantAccessGate(
    PlatformDbContext platform,
    SessionStore sessions,
    TwoFactorPolicy twoFactor,
    TenantSelector selector,
    CurrentAccess current,
    IServiceProvider services,
    TimeProvider clock,
    ILogger<TenantAccessGate> logger)
{
    /// <param name="session">İsteği yapan kişinin oturumu.</param>
    /// <param name="tenantId">Adresteki firma.</param>
    /// <param name="area">Adresin alanı. Bir alandaki erişim ötekini açmaz.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    public async Task EnterAsync(UserSession session, int tenantId, AccessArea area, CancellationToken cancellationToken)
    {
        await RequireSessionAsync(session, entersCompany: area == AccessArea.Company, cancellationToken);

        var userId = session.UserId;
        var access = await OpenAccesses(userId, area).FirstOrDefaultAsync(a => a.Company.Id == tenantId, cancellationToken)
            ?? throw Refuse(tenantId, userId, area);

        // Erişim denetiminden sonra: firmanın kapalı olduğunu yalnız erişimi olan kişi görür.
        await selector.SelectAsync(tenantId, cancellationToken);
        if (access.EmployeeId is { } employeeId
            && !await AllowsLoginAsync(tenantId, employeeId, access.GrantedAtUtc, cancellationToken))
        {
            throw Refuse(tenantId, userId, area);
        }

        current.Enter(access.Company.Name, access.Company.Role, access.EmployeeId);
    }

    /// <summary>Kişinin bu alandan girebildiği firmalar. Hiçbirine bağlanmaz; her biri yine <see cref="EnterAsync"/> ister.</summary>
    public async Task<IReadOnlyList<AccessibleCompany>> ListOpenAsync(
        UserSession session, AccessArea area, CancellationToken cancellationToken)
    {
        await RequireSessionAsync(session, entersCompany: false, cancellationToken);
        return await OpenAccesses(session.UserId, area).Select(a => a.Company).ToListAsync(cancellationToken);
    }

    private IQueryable<OpenAccess> OpenAccesses(string userId, AccessArea area)
    {
        var roles = area.Roles();
        return platform.TenantAccesses
            .Where(a => a.UserId == userId && a.RevokedAtUtc == null && roles.Contains(a.Role))
            .Join(platform.Tenants, a => a.TenantId, t => t.Id, (a, t) => new OpenAccess
            {
                Company = new AccessibleCompany { Id = t.Id, Name = t.Name, Role = a.Role },
                EmployeeId = a.EmployeeId,
                GrantedAtUtc = a.GrantedAtUtc,
            });
    }

    /// <remarks>
    /// Firmanın bağlamı ancak firma seçildikten sonra oluşabildiği için kurucuda değil burada istenir. Kayıt
    /// bulunamıyorsa (yedekten dönmüş bir firma gibi) kapalı sayılır.
    /// </remarks>
    private async Task<bool> AllowsLoginAsync(
        int tenantId, int employeeId, DateTime grantedAtUtc, CancellationToken cancellationToken)
    {
        try
        {
            var employee = await services.GetRequiredService<TenantDbContext>().Set<Employee>().AsNoTracking()
                .Include(e => e.PastEmployments)
                .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken);
            return employee?.AllowsLogin(grantedAtUtc, clock.TodayInTurkey()) ?? false;
        }
        catch (Exception ex) when (TenantDatabase.IsSqlFailure(ex) && !cancellationToken.IsCancellationRequested)
        {
            // Kapıdan ham çıkan SQL hatası platform veritabanınınki sayılır; bu, firmanınkidir.
            throw new TenantUnavailableException(tenantId, "çalışanın kaydı okunamadı", ex);
        }
    }

    /// <summary>
    /// Firma yoksa da aynı yanıt: numara deneyen biri hangi firmaların kayıtlı olduğunu öğrenmesin.
    /// </summary>
    private NotFoundException Refuse(int tenantId, string userId, AccessArea area)
    {
        logger.LogWarning(
            "Firmaya erişim reddedildi. Firma={TenantId} Kişi={UserId} Alan={Area}", tenantId, userId, area);
        return new NotFoundException("Firma bulunamadı.");
    }

    /// <summary>
    /// İki adımlı giriş açıldığında ve sıfırlandığında kişinin bütün oturumları kapanır. Bu yüzden iki
    /// koşul birlikte aranır: girişi açık bir hesabın açık oturumu, kodla girilmiş oturumdur.
    /// </summary>
    /// <param name="session">İsteği yapan kişinin oturumu.</param>
    /// <param name="entersCompany">
    /// Firmanın verisine giriliyor. O zaman hesabın rollerine bakılmadan şarttır: rol, bu okuma ile erişim kaydının okunması
    /// arasında verilmiş olabilir.
    /// </param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    private async Task RequireSessionAsync(UserSession session, bool entersCompany, CancellationToken cancellationToken)
    {
        // Oturum en son okunur: iki adımlı giriş açılınca eski oturumlar kapandığı için, ondan sonra açık
        // görülen oturum kodla girilmiştir. İki okuma tek sorguda birleştirilirse bu sıra garanti olmaz.
        var twoFactorEnabled = await platform.Users.AnyAsync(
            u => u.Id == session.UserId && u.TwoFactorEnabled, cancellationToken);
        if (!await sessions.IsOpenAsync(session, cancellationToken))
        {
            throw new UnauthorizedException("Oturum sona erdi, yeniden giriş yapın.");
        }

        if (!twoFactorEnabled && (entersCompany || await twoFactor.IsRequiredAsync(session.UserId, cancellationToken)))
        {
            throw new ForbiddenException(
                "Devam etmek için önce iki adımlı girişi kurun.", ErrorCodes.TwoFactorSetupRequired);
        }
    }

    private sealed record OpenAccess
    {
        public required AccessibleCompany Company { get; init; }

        public required int? EmployeeId { get; init; }

        public required DateTime GrantedAtUtc { get; init; }
    }
}
