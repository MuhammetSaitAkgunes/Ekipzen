using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Firma veritabanları platformla aynı sunucuda, aynı SQL kullanıcısıyla açılır; yalnız veritabanı
/// adı değişir. Ayrı bir ayar olsaydı şifreleme ve sertifika denetimi iki yerde tutulurdu.
/// </summary>
public sealed class TenantConnectionStrings(IConfiguration configuration)
{
    public string Platform => configuration.GetConnectionString("PlatformConnection")!;

    /// <remarks>
    /// SqlClient açılamayan veritabanını varsayılan olarak 10 saniye bekleyip yeniden dener; kapalı
    /// firmada her istek o kadar askıda kalırdı.
    /// </remarks>
    public string For(string databaseName) =>
        new SqlConnectionStringBuilder(Platform) { InitialCatalog = databaseName, ConnectRetryInterval = 1 }
            .ConnectionString;

    /// <remarks>
    /// Operatör işleri için. Havuz, açılamayan bağlantının hatasını bir süre saklar; sorunu giderip hemen
    /// yeniden deneyen operatör eski hatayı görürdü. Yeniden bağlanma da kapalıdır: SqlClient kopan
    /// bağlantıyı sessizce ada göre yeniler ve damgası okunmamış bir veritabanıyla sürebilirdi.
    /// </remarks>
    public string ForSingleUse(string databaseName) =>
        new SqlConnectionStringBuilder(For(databaseName)) { Pooling = false, ConnectRetryCount = 0 }
            .ConnectionString;
}
