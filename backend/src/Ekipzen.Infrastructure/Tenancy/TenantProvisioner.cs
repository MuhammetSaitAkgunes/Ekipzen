using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Sıra önemlidir: her adım, kendisinden önceki kesintinin bıraktığı yerden yeniden çalışabilir.
/// Firma ancak en sonda açılır, o ana kadar kimse erişemez.
/// </summary>
public sealed class TenantProvisioner(
    PlatformDbContext platform,
    TenantDatabase database,
    TenantConnectionStrings connections,
    IInvitationService invitations,
    TimeProvider clock,
    ILogger<TenantProvisioner> logger) : ITenantProvisioner
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<ProvisionTenantResult> ProvisionAsync(
        ProvisionTenantCommand request, CancellationToken cancellationToken)
    {
        await using var provisioningLock = await ProvisioningLock.AcquireAsync(
            connections.Platform, request.DatabaseName, cancellationToken);

        var tenant = await FindResumableAsync(request, cancellationToken) ?? NewTenant(request);
        await database.EnsureUsableAsync(tenant, cancellationToken);
        await RegisterAsync(tenant, cancellationToken);
        await database.InstallAsync(tenant, cancellationToken);

        // Gönderilen davet geri alınamaz; önce veritabanının gerçekten bu firmanın olduğu kesinleşir.
        await database.EnsureReadyAsync(tenant, cancellationToken);

        // Davet, firma açılmadan önce: e-posta gitmezse kurulum yarım kalır ve istek tekrarlanabilir.
        var invitation = await invitations.InviteByOperatorAsync(
            request.AdminName, request.AdminEmail, tenant.Name, cancellationToken);
        await ActivateAsync(tenant, invitation.UserId, cancellationToken);

        return new ProvisionTenantResult(tenant.Id, invitation.EmailSent);
    }

    private async Task<Tenant?> FindResumableAsync(ProvisionTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await platform.Tenants
            .FirstOrDefaultAsync(t => t.DatabaseName == request.DatabaseName, cancellationToken);
        if (tenant is null)
        {
            return null;
        }

        if (tenant.Status != TenantStatus.Provisioning)
        {
            throw new ConflictException($"Bu veritabanı zaten \"{tenant.Name}\" firmasına bağlı.");
        }

        // Ad denetlenmeseydi yanlış yazılan veritabanı adı başka bir firmanın kurulumunu sürdürürdü.
        if (tenant.Name != request.CompanyName.Trim())
        {
            throw new ConflictException(
                $"Bu veritabanında \"{tenant.Name}\" firmasının yarım kurulumu var; sürdürmek için aynı firma adını yazın.");
        }

        return tenant;
    }

    private Tenant NewTenant(ProvisionTenantCommand request) => new()
    {
        Name = request.CompanyName.Trim(),
        DatabaseName = request.DatabaseName,
        DatabaseStamp = Guid.NewGuid(),
        CreatedAtUtc = Now,
    };

    /// <summary>
    /// Kayıt, veritabanı doğrulandıktan sonra ama ona dokunulmadan önce yazılır: reddedilen istek
    /// geride kayıt, kesilen kurulum da sahipsiz veritabanı bırakmaz.
    /// </summary>
    private async Task RegisterAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        if (platform.Entry(tenant).State == EntityState.Detached)
        {
            platform.Tenants.Add(tenant);
            await platform.SaveChangesAsync(cancellationToken);
        }

        logger.LogInformation(
            "Firma kurulumu sürüyor. Firma={TenantId} Veritabanı={DatabaseName}", tenant.Id, tenant.DatabaseName);
    }

    private async Task ActivateAsync(Tenant tenant, string adminUserId, CancellationToken cancellationToken)
    {
        platform.TenantAccesses.Add(TenantAccess.ForCompanyAdmin(adminUserId, tenant.Id, Now));
        tenant.Status = TenantStatus.Active;
        await platform.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Firma açıldı. Firma={TenantId}", tenant.Id);
    }
}
