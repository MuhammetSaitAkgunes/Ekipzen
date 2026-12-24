namespace Ekipzen.Domain.Platform;

/// <summary>
/// Oturum yenileme kaydı. Firma bilgisi taşımaz: oturum yalnız kişinin kim olduğunu söyler,
/// firma adresten okunur. Böylece iki sekmede iki firma birbirini değiştirmez.
/// </summary>
public sealed class RefreshToken
{
    public int Id { get; private set; }

    public required string UserId { get; init; }

    /// <summary>
    /// Bir girişten doğan bütün yenilemelerin ortak kimliği. Çalınmış bir token ikinci kez
    /// kullanılınca yalnız o oturum kapanır, kişinin öteki cihazları etkilenmez.
    /// </summary>
    public required Guid SessionId { get; init; }

    /// <summary>Girişin yapıldığı an. Yenilemeler bunu değiştirmez; oturumun en uzun ömrü buradan sayılır.</summary>
    public required DateTime SessionStartedAtUtc { get; init; }

    /// <summary>Ham token saklanmaz; veritabanını okuyan biri oturum açamamalı.</summary>
    public required string TokenHash { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required DateTime ExpiresAtUtc { get; init; }

    public DateTime? RevokedAtUtc { get; set; }
}
