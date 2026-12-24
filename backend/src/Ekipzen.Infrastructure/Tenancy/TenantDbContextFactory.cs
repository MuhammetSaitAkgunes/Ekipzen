using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>Yalnız <c>dotnet ef</c> kullanır. Migration üretimi veritabanına bağlanmaz.</summary>
public sealed class TenantDbContextFactory : IDesignTimeDbContextFactory<TenantDbContext>
{
    public TenantDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TenantDbContext>();
        options.UseTenantDatabase("Server=localhost;Database=EkipzenFirma;Trusted_Connection=True");
        return new TenantDbContext(options.Options, new CurrentTenant());
    }
}
