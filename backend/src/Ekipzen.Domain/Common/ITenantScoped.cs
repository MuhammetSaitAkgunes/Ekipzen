namespace Ekipzen.Domain.Common;

/// <summary>
/// Firma veritabanındaki her kaydın sahibi. Değeri uygulama kodu yazmaz: kayıt eklenirken
/// firma veritabanı bağlamı damgalar, okurken de buna göre süzer.
/// </summary>
public interface ITenantScoped
{
    int TenantId { get; }
}
