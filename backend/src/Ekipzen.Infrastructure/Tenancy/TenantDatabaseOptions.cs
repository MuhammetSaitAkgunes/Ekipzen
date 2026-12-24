using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Tenancy;

public static class TenantDatabaseOptions
{
    public static DbContextOptionsBuilder UseTenantDatabase(
        this DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseSqlServer(
            connectionString, sql => sql.UseCompatibilityLevel(PlatformDatabaseOptions.SqlServer2019));
}
