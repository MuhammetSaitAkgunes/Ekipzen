using Ekipzen.Infrastructure.Platform;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Platform;

/// <summary>
/// Boş veritabanını panelin yerine fikstür açar, çünkü uygulama veritabanı oluşturmaz.
/// Ardından platform migration'ı gerçek SQL Server'da koşar.
/// </summary>
public sealed class PlatformVeritabaniFiksturu : IAsyncLifetime
{
    private static readonly string Sunucu =
        Environment.GetEnvironmentVariable("EKIPZEN_TEST_SQL")
        ?? "Server=localhost;Trusted_Connection=True;TrustServerCertificate=True";

    private readonly string _veritabani = $"EkipzenPlatformTest_{Guid.NewGuid():N}";

    public string BaglantiDizesi =>
        new SqlConnectionStringBuilder(Sunucu) { InitialCatalog = _veritabani }.ConnectionString;

    public PlatformDbContext YeniBaglam()
    {
        var secenekler = new DbContextOptionsBuilder<PlatformDbContext>();
        secenekler.UsePlatformDatabase(BaglantiDizesi);
        return new PlatformDbContext(secenekler.Options);
    }

    public async Task InitializeAsync()
    {
        await SunucudaCalistirAsync($"CREATE DATABASE [{_veritabani}] COLLATE Turkish_CI_AS");

        await using var baglam = YeniBaglam();
        await baglam.Database.MigrateAsync();
    }

    public Task DisposeAsync() => SunucudaCalistirAsync(
        $"ALTER DATABASE [{_veritabani}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_veritabani}]");

    private static async Task SunucudaCalistirAsync(string sql)
    {
        await using var baglanti = new SqlConnection(Sunucu);
        await baglanti.OpenAsync();
        await using var komut = new SqlCommand(sql, baglanti);
        await komut.ExecuteNonQueryAsync();
    }
}
