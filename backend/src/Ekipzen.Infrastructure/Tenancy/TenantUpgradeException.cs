namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>Taşıma yarıda kaldı. Her migration ayrı işlemdir: hata verenden öncekiler kalıcıdır.</summary>
/// <param name="applied">Hatadan önce uygulananlar; veritabanı artık okunamıyorsa <c>null</c>.</param>
public sealed class TenantUpgradeException(IReadOnlyList<string>? applied, Exception innerException)
    : Exception("Firmanın tablolarını taşıma yarıda kaldı.", innerException)
{
    public IReadOnlyList<string>? Applied { get; } = applied;
}
