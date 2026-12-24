namespace Ekipzen.Domain.Platform;

/// <summary>
/// Kabul edilmiş doğrulama kodu. Kod birkaç dakika geçerli kalır; omuz üstünden görülen bir kod
/// ikinci kez kullanılamasın diye o süre boyunca burada durur.
/// </summary>
public sealed class UsedTwoFactorCode
{
    public required string UserId { get; init; }

    public required string Code { get; init; }

    public required DateTime UsedAtUtc { get; init; }
}
