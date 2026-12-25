using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Personnel;

/// <summary>
/// TC kimlik numarası özetinin firmaya özel gizli anahtarı, şifreli. Firmada tek satırdır ve hiç değişmez:
/// değişseydi eski özetler tutmaz, aynı kişi ikinci kez kaydedilebilirdi.
/// </summary>
public sealed class NationalIdKey : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required string ProtectedKey { get; init; }
}
