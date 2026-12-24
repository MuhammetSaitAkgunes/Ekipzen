namespace Ekipzen.Domain.Platform;

/// <summary>Kişinin bir firmadaki rolü. Aynı kişi bir firmada yetkili, ötekinde müşavir olabilir.</summary>
public enum AccessRole
{
    CompanyAdmin,
    Advisor,
}
