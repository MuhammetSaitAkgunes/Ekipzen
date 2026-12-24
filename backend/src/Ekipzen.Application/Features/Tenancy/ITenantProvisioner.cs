namespace Ekipzen.Application.Features.Tenancy;

/// <summary>Firma kurmanın tek yolu.</summary>
public interface ITenantProvisioner
{
    /// <summary>
    /// Önceden açılmış boş veritabanını doğrular, firmayı oraya kurar ve yetkilisini davet eder.
    /// Yarıda kalan kurulum aynı istek tekrarlanınca kaldığı yerden sürer.
    /// </summary>
    Task<ProvisionTenantResult> ProvisionAsync(ProvisionTenantCommand request, CancellationToken cancellationToken);
}
