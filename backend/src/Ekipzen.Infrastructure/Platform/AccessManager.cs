using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Access;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Domain.Platform;
using Microsoft.AspNetCore.Identity;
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
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<GrantAccessResult> GrantAsync(GrantAccessCommand request, CancellationToken cancellationToken)
    {
        var tenant = await FindInstalledAsync(request.TenantId, cancellationToken);
        var accesses = (await AccessesAsync(request.TenantId, request.Email)).Where(a => a.Role != AccessRole.Employee);
        var open = await accesses.FirstOrDefaultAsync(a => a.RevokedAtUtc == null, cancellationToken);
        if (open is not null && !IsSame(open, request))
        {
            throw new ConflictException("Bu kişinin bu firmada başka bilgilerle açık bir erişimi var. Önce onu kapatın.");
        }

        if (open is null && await IsConsentUsedAsync(accesses, request, cancellationToken))
        {
            throw new ConflictException(
                "Bu onayla açılmış erişim kapatılmış. Yeniden açmak için firmadan yeni bir yazılı onay alın.");
        }

        // Davet, erişimden önce: e-posta gitmezse erişim açılmaz ve istek tekrarlanabilir.
        var invitation = await invitations.InviteByOperatorAsync(request.Name, request.Email, tenant.Name, cancellationToken);
        if (open is null)
        {
            await OpenAsync(Create(request, invitation.UserId), cancellationToken);
        }

        return new GrantAccessResult(AccessOpened: open is null, invitation.EmailSent);
    }

    public async Task RevokeAsync(RevokeAccessCommand request, CancellationToken cancellationToken)
    {
        var accesses = await AccessesAsync(request.TenantId, request.Email);
        var open = await accesses.Where(a => a.RevokedAtUtc == null).ToListAsync(cancellationToken);
        if (open.Count == 0)
        {
            throw new NotFoundException("Bu kişinin bu firmada açık erişimi yok.");
        }

        // Çalışan girişi açık kalsaydı operatör kişiyi firmadan çıkardığını sanırdı.
        open.ForEach(a => a.Revoke(Now));
        await platform.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Erişim kapatıldı. Firma={TenantId} Kişi={UserId} Roller={Roles}",
            request.TenantId, open[0].UserId, open.Select(a => a.Role));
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

    /// <summary>Kişinin bu firmadaki açık ve kapanmış erişimleri. Hesabı yoksa boştur.</summary>
    private async Task<IQueryable<TenantAccess>> AccessesAsync(int tenantId, string email)
    {
        var userId = (await users.FindByEmailAsync(email.Trim()))?.Id;
        return platform.TenantAccesses.Where(a => a.UserId == userId && a.TenantId == tenantId);
    }

    /// <summary>
    /// Kapanan erişimin onayı da biter: davet yenilemek için saklanan eski istek, erişimi yeniden
    /// açmamalı. Firma yetkilisinde onay yoktur, bu kural onu etkilemez.
    /// </summary>
    private static Task<bool> IsConsentUsedAsync(
        IQueryable<TenantAccess> accesses, GrantAccessCommand request, CancellationToken cancellationToken)
    {
        var givenBy = request.ConsentGivenBy?.Trim();
        return accesses.AnyAsync(
            a => a.ConsentGivenBy != null && a.ConsentGivenBy == givenBy && a.ConsentDate == request.ConsentDate,
            cancellationToken);
    }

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
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            throw new ConflictException("Bu kişiye aynı anda başka bir istekle erişim açıldı.");
        }

        logger.LogInformation(
            "Erişim açıldı. Firma={TenantId} Kişi={UserId} Rol={Role}", access.TenantId, access.UserId, access.Role);
    }
}
