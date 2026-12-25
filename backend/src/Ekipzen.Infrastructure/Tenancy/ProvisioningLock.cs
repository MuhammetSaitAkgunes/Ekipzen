namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>Aynı veritabanında kurulum ve tablo güncellemesi birbirinin arasına giremez.</summary>
internal static class ProvisioningLock
{
    /// <remarks>Veritabanı adında büyük küçük harf ayrılmaz, kilit adında ayrılır.</remarks>
    public static Task<AppLock> AcquireAsync(
        string platformConnectionString, string databaseName, CancellationToken cancellationToken) =>
        AppLock.AcquireAsync(
            platformConnectionString,
            $"Ekipzen.Provisioning:{databaseName.ToUpperInvariant()}",
            "Bu veritabanında bir kurulum ya da güncelleme şu an sürüyor.",
            cancellationToken);
}
