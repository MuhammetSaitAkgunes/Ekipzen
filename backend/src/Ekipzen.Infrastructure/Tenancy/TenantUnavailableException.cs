namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Firma kayıtlı olsa da verisine şu an güvenle erişilemiyor (503). Neden günlük içindir,
/// kullanıcıya gösterilmez.
/// </summary>
public sealed class TenantUnavailableException(int tenantId, string reason, Exception? innerException = null)
    : Exception($"Firma {tenantId} açılamadı: {reason}.", innerException);
