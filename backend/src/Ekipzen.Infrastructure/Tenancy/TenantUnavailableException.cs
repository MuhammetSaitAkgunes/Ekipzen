namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>Firma kayıtlı olsa da verisine şu an güvenle erişilemiyor. Neden günlük içindir, kullanıcıya gösterilmez.</summary>
public sealed class TenantUnavailableException(int tenantId, string reason)
    : Exception($"Firma {tenantId} açılamadı: {reason}.");
