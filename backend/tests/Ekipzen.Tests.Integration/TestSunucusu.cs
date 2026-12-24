using Microsoft.Data.SqlClient;

namespace Ekipzen.Tests.Integration;

/// <summary>Hosting panelinin yerini tutar: uygulama veritabanı oluşturmaz ve silmez, testler burada açar.</summary>
internal static class TestSunucusu
{
    private static readonly string Sunucu =
        Environment.GetEnvironmentVariable("EKIPZEN_TEST_SQL")
        ?? "Server=localhost;Trusted_Connection=True;TrustServerCertificate=True";

    public static string BaglantiDizesi(string veritabani) =>
        new SqlConnectionStringBuilder(Sunucu) { InitialCatalog = veritabani }.ConnectionString;

    public static Task AcAsync(string veritabani, string harmanlama = "Turkish_CI_AS") =>
        CalistirAsync("master", $"CREATE DATABASE [{veritabani}] COLLATE {harmanlama}");

    public static Task SilAsync(string veritabani) => CalistirAsync(
        "master",
        $"""
         IF DB_ID(N'{veritabani}') IS NOT NULL
         BEGIN
             ALTER DATABASE [{veritabani}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
             DROP DATABASE [{veritabani}];
         END
         """);

    public static async Task CalistirAsync(string veritabani, string sql)
    {
        await using var baglanti = new SqlConnection(BaglantiDizesi(veritabani));
        await baglanti.OpenAsync();
        await using var komut = new SqlCommand(sql, baglanti);
        await komut.ExecuteNonQueryAsync();
    }

    public static async Task<T> OkuAsync<T>(string veritabani, string sql)
    {
        await using var baglanti = new SqlConnection(BaglantiDizesi(veritabani));
        await baglanti.OpenAsync();
        await using var komut = new SqlCommand(sql, baglanti);
        return (T)(await komut.ExecuteScalarAsync())!;
    }
}
