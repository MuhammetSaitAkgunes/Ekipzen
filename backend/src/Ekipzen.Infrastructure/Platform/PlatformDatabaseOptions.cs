using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Ekipzen.Infrastructure.Platform;

public static class PlatformDatabaseOptions
{
    /// <summary>Üretim SQL Server 2019'dur; daha yeni sürüme özgü SQL üretilmemeli.</summary>
    internal const int SqlServer2019 = 150;

    public static DbContextOptionsBuilder UsePlatformDatabase(
        this DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseSqlServer(connectionString, sql => sql.UseCompatibilityLevel(SqlServer2019))

            // Hatanın metninde satırın değeri bulunabilir, günlüğe yazılmaz. Hata çağırana yine ulaşır.
            .ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.SaveChangesFailed));
}
