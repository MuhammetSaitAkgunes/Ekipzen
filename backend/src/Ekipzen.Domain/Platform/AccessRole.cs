namespace Ekipzen.Domain.Platform;

/// <summary>Kişinin bir firmadaki rolü. Aynı kişi bir firmada yetkili, ötekinde müşavir olabilir.</summary>
public enum AccessRole
{
    CompanyAdmin,
    Advisor,

    /// <summary>Firmanın personeli. Yalnız kendi kaydının kendisine açık kısmına girer (<see cref="AccessArea.Self"/>).</summary>
    Employee,
}
