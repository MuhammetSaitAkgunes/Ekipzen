using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Platform;

/// <summary>
/// Boş veritabanını panelin yerine fikstür açar, çünkü uygulama veritabanı oluşturmaz.
/// Ardından platform migration'ı gerçek SQL Server'da koşar.
/// </summary>
public sealed class PlatformVeritabaniFiksturu : IAsyncLifetime
{
    private readonly string _veritabani = $"EkipzenPlatformTest_{Guid.NewGuid():N}";

    public string Ad => _veritabani;

    public string BaglantiDizesi => TestSunucusu.BaglantiDizesi(_veritabani);

    public PlatformDbContext YeniBaglam()
    {
        var secenekler = new DbContextOptionsBuilder<PlatformDbContext>();
        secenekler.UsePlatformDatabase(BaglantiDizesi);
        return new PlatformDbContext(secenekler.Options);
    }

    public async Task InitializeAsync()
    {
        await TestSunucusu.AcAsync(_veritabani);

        await using var baglam = YeniBaglam();
        await baglam.Database.MigrateAsync();
    }

    public Task DisposeAsync() => TestSunucusu.SilAsync(_veritabani);
}
