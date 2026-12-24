using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ekipzen.Infrastructure.Platform;

/// <summary>Yalnız <c>dotnet ef</c> kullanır. Migration üretimi veritabanına bağlanmaz.</summary>
public sealed class PlatformDbContextFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PlatformDbContext>();
        options.UsePlatformDatabase("Server=localhost;Database=EkipzenPlatform;Trusted_Connection=True");
        return new PlatformDbContext(options.Options);
    }
}
