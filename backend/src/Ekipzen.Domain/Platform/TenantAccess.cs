namespace Ekipzen.Domain.Platform;

/// <summary>
/// Bir kişinin bir firmaya hangi rolle girdiği. Kapatılan kayıt silinmez; kimin ne zaman
/// eriştiği ve firmanın onayı kanıt olarak kalır.
/// </summary>
public sealed class TenantAccess
{
    private TenantAccess()
    {
    }

    public int Id { get; private set; }

    public string UserId { get; private set; } = string.Empty;

    public int TenantId { get; private set; }

    public AccessRole Role { get; private set; }

    /// <summary>Müşavire erişim verilmesini firma adına onaylayan kişi.</summary>
    public string? ConsentGivenBy { get; private set; }

    public DateOnly? ConsentDate { get; private set; }

    public DateTime GrantedAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    public static TenantAccess ForCompanyAdmin(string userId, int tenantId, DateTime grantedAtUtc) =>
        Create(userId, tenantId, AccessRole.CompanyAdmin, grantedAtUtc);

    /// <summary>Müşavir erişimi firmanın yazılı onayı olmadan açılamaz (karar: 24.12.2026).</summary>
    public static TenantAccess ForAdvisor(
        string userId, int tenantId, string consentGivenBy, DateOnly consentDate, DateTime grantedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(consentGivenBy);
        ArgumentOutOfRangeException.ThrowIfEqual(consentDate, default);

        var access = Create(userId, tenantId, AccessRole.Advisor, grantedAtUtc);
        access.ConsentGivenBy = consentGivenBy.Trim();
        access.ConsentDate = consentDate;
        return access;
    }

    /// <summary>İlk kapanış zamanı korunur; ikinci çağrı kaydı değiştirmez.</summary>
    public void Revoke(DateTime revokedAtUtc) => RevokedAtUtc ??= revokedAtUtc;

    private static TenantAccess Create(string userId, int tenantId, AccessRole role, DateTime grantedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return new TenantAccess
        {
            UserId = userId,
            TenantId = tenantId,
            Role = role,
            GrantedAtUtc = grantedAtUtc,
        };
    }
}
