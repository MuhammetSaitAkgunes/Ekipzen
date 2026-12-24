namespace Ekipzen.Application.Features.Tenancy;

/// <summary>Kurulu firmaların tablolarını çalışan sürüme taşımanın tek yolu.</summary>
public interface ITenantUpgrader
{
    /// <summary>
    /// Bütün firmaları sırayla günceller. Birinin hatası ötekileri durdurmaz; yeniden çağrılınca yalnız
    /// eksik kalanlar uygulanır.
    /// </summary>
    Task<UpgradeTenantsResult> UpgradeAllAsync(CancellationToken cancellationToken);
}
