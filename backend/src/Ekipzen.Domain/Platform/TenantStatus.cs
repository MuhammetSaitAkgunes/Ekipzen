namespace Ekipzen.Domain.Platform;

/// <summary>Firmanın yaşam döngüsü. Yalnız <see cref="Active"/> erişime izin verir.</summary>
public enum TenantStatus
{
    /// <summary>Kurulum sürüyor ya da yarıda kaldı.</summary>
    Provisioning,

    Active,

    /// <summary>Bakım ya da geri yükleme sürüyor.</summary>
    Frozen,
}
