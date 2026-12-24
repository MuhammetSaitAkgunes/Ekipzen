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

    public string For(string databaseName) =>
        new SqlConnectionStringBuilder(Platform) { InitialCatalog = databaseName }.ConnectionString;
}
