using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Access;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Domain.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Platform;

public sealed class AccessManager(
    PlatformDbContext platform,
    UserManager<PlatformUser> users,
    IInvitationService invitations,
    TimeProvider clock,
    ILogger<AccessManager> logger) : IAccessManager
{
    private const int DuplicateKey = 2601;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<GrantAccessResult> GrantAsync(GrantAccessCommand request, CancellationToken cancellationToken)
    {
        var tenant = await FindInstalledAsync(request.TenantId, cancellationToken);
        var open = await FindOpenAsync(request.TenantId, request.Email, cancellationToken);
        if (open is not null && !IsSame(open, request))
        {
            throw new ConflictException("Bu kişinin bu firmada başka bilgilerle açık bir erişimi var. Önce onu kapatın.");
        }

        // Davet, erişimden önce: e-posta gitmezse erişim açılmaz ve istek tekrarlanabilir.
        var invitation = await invitations.InviteAsync(request.Name, request.Email, tenant.Name, cancellationToken);
        if (open is null)
        {
            await OpenAsync(Create(request, invitation.UserId), cancellationToken);
        }

        return new GrantAccessResult(AccessOpened: open is null, invitation.EmailSent);
    }

    public async Task RevokeAsync(RevokeAccessCommand request, CancellationToken cancellationToken)
    {
        var access = await FindOpenAsync(request.TenantId, request.Email, cancellationToken)
            ?? throw new NotFoundException("Bu kişinin bu firmada açık erişimi yok.");

        access.Revoke(Now);
        await platform.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Erişim kapatıldı. Firma={TenantId} Kişi={UserId}", access.TenantId, access.UserId);
    }

    /// <summary>
    /// Kurulumu süren firmaya erişim açılmaz: kurulum kendi yetkilisini en sonda ekler ve önceden
    /// açılmış bir erişimle çakışıp hiç tamamlanamazdı.
    /// </summary>
    private async Task<Tenant> FindInstalledAsync(int tenantId, CancellationToken cancellationToken)
    {
        var tenant = await platform.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new NotFoundException("Firma bulunamadı.");

        return tenant.Status != TenantStatus.Provisioning
            ? tenant
            : throw new ConflictException("Firmanın kurulumu bitmemiş. Önce kurulum isteğini yeniden gönderin.");
    }

    private async Task<TenantAccess?> FindOpenAsync(int tenantId, string email, CancellationToken cancellationToken) =>
        await users.FindByEmailAsync(email.Trim()) is { } user
            ? await platform.TenantAccesses.FirstOrDefaultAsync(
                a => a.UserId == user.Id && a.TenantId == tenantId && a.RevokedAtUtc == null, cancellationToken)
            : null;

    private static bool IsSame(TenantAccess open, GrantAccessCommand request) =>
        open.Role == request.Role
        && open.ConsentGivenBy == request.ConsentGivenBy?.Trim()
        && open.ConsentDate == request.ConsentDate;

    private TenantAccess Create(GrantAccessCommand request, string userId) => request.Role switch
    {
        AccessRole.CompanyAdmin => TenantAccess.ForCompanyAdmin(userId, request.TenantId, Now),
        AccessRole.Advisor => TenantAccess.ForAdvisor(
            userId, request.TenantId, request.ConsentGivenBy!, request.ConsentDate.GetValueOrDefault(), Now),
        _ => throw new InvalidOperationException($"{request.Role} rolüyle erişim açma tanımlı değil."),
    };

    private async Task OpenAsync(TenantAccess access, CancellationToken cancellationToken)
    {
        platform.TenantAccesses.Add(access);
        try
        {
            await platform.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: DuplicateKey })
        {
            throw new ConflictException("Bu kişiye aynı anda başka bir istekle erişim açıldı.");
        }

        logger.LogInformation(
            "Erişim açıldı. Firma={TenantId} Kişi={UserId} Rol={Role}", access.TenantId, access.UserId, access.Role);
    }
}
