using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Kapsamı bir firmaya bağlar. Kişinin o firmaya yetkisi olup olmadığına bakmaz; istekte bunu
/// <see cref="TenantAccessGate"/> denetler. Başka yerden çağrılmasını mimari test engeller.
/// </summary>
public sealed class TenantSelector(
    PlatformDbContext platform,
    TenantDatabase database,
    TenantConnectionStrings connections,
    CurrentTenant current)
{
    public async Task SelectAsync(int tenantId, CancellationToken cancellationToken)
    {
        var tenant = await platform.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new TenantUnavailableException(tenantId, "kaydı yok");

        if (tenant.Status != TenantStatus.Active)
        {
            throw new TenantUnavailableException(tenantId, $"durumu {tenant.Status}");
        }

        // Denetim seçimden önce: hatayı yutan bir çağıran elinde açık bir bağlamla kalmasın.
        await database.EnsureReadyAsync(tenant, cancellationToken);
        current.Select(tenant.Id, connections.For(tenant.DatabaseName));
    }
}
