namespace Ekipzen.Domain.Platform;

/// <summary>
/// Bir firmanın verisine açılan iki ayrı kapı. Aynı kişi aynı firmada hem yetkili hem çalışan olabilir; hangi yetkiyle
/// girdiğini erişim kaydı değil, istediği adres belirler.
/// </summary>
public enum AccessArea
{
    /// <summary>Firmanın bütün verisi: firma yetkilisi ve müşavir.</summary>
    Company,

    /// <summary>Çalışanın kendi kaydı.</summary>
    Self,
}

public static class AccessAreas
{
    /// <summary>
    /// Alana girebilen roller. Firma alanı tek tek sayılır: ileride eklenen bir rol, buraya yazılmadıkça firmanın
    /// verisine giremez.
    /// </summary>
    public static IReadOnlyList<AccessRole> Roles(this AccessArea area) => area == AccessArea.Self
        ? [AccessRole.Employee]
        : [AccessRole.CompanyAdmin, AccessRole.Advisor];
}
