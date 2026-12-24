namespace Ekipzen.Domain.Platform;

/// <summary>Bir müşteri firması. Özlük verisi burada değil, <see cref="DatabaseName"/> veritabanındadır.</summary>
public sealed class Tenant
{
    public int Id { get; private set; }

    public required string Name { get; set; }

    /// <summary>
    /// Yalnız kayıt açılırken yazılır: yedekleme ve geri yükleme firmayı bu adla bulur, sonradan
    /// değişirse kayıtlar başka bir veritabanına yönlenir.
    /// </summary>
    public required string DatabaseName { get; init; }

    /// <summary>
    /// Kurulumda üretilir ve firma veritabanına da yazılır. İkisi uyuşmuyorsa bağlantı başka bir
    /// firmanın veritabanına gidiyordur. Firma numarası bunun yerine geçmez: platform veritabanı
    /// yeniden kurulursa numaralar baştan başlar.
    /// </summary>
    public required Guid DatabaseStamp { get; init; }

    public TenantStatus Status { get; set; } = TenantStatus.Provisioning;

    public required DateTime CreatedAtUtc { get; init; }
}
