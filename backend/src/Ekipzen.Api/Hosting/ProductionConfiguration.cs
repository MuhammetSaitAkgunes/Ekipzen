using Microsoft.Data.SqlClient;

namespace Ekipzen.Api.Hosting;

/// <summary>
/// Üretim açılış kapısı: eksik ya da güvensiz ayarla uygulama hiç açılmaz. Hataya ayarın adı
/// yazılır, değeri yazılmaz.
/// </summary>
public static class ProductionConfiguration
{
    public static void EnsureValid(IConfiguration configuration, string contentRoot)
    {
        var errors = GetErrors(configuration, contentRoot);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Üretim yapılandırması reddedildi: " + string.Join(" ", errors));
        }
    }

    public static IReadOnlyList<string> GetErrors(IConfiguration configuration, string contentRoot) =>
    [
        .. WebErrors(configuration),
        .. SqlErrors(configuration.GetConnectionString("PlatformConnection")),
        .. EmailErrors(configuration),
        .. KeyErrors(configuration, contentRoot),
        .. DocumentErrors(configuration, contentRoot),
        .. OperatorErrors(configuration[OperatorKey.SettingName]),
    ];

    private static IEnumerable<string> WebErrors(IConfiguration configuration)
    {
        var hosts = (configuration["AllowedHosts"] ?? string.Empty)
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (hosts.Length == 0 || hosts.Any(h => Uri.CheckHostName(h) == UriHostNameType.Unknown))
        {
            yield return "AllowedHosts açık alan adları içermeli; joker kabul edilmez.";
        }

        // Davet bağlantısı bu adresle kurulur; yanlış adres token'ı başka bir siteye götürür.
        if (!IsHttpsOrigin(configuration["App:BaseUrl"], out var host)
            || !hosts.Contains(host, StringComparer.OrdinalIgnoreCase))
        {
            yield return "App:BaseUrl, AllowedHosts içindeki bir ad için tam HTTPS adresi olmalı.";
        }
    }

    private static IEnumerable<string> SqlErrors(string? connectionString)
    {
        if (!TryParse(connectionString, out var sql))
        {
            yield return "ConnectionStrings:PlatformConnection geçersiz.";
            yield break;
        }

        if (sql.DataSource.Length == 0 || sql.InitialCatalog.Length == 0)
        {
            yield return "ConnectionStrings:PlatformConnection sunucu ve veritabanı adı içermeli.";
        }

        if (sql.Encrypt.Equals(SqlConnectionEncryptOption.Optional) || sql.TrustServerCertificate)
        {
            yield return "ConnectionStrings:PlatformConnection şifreli ve sertifikası doğrulanan bağlantı istemeli.";
        }

        if (string.Equals(sql.UserID, "sa", StringComparison.OrdinalIgnoreCase))
        {
            yield return "ConnectionStrings:PlatformConnection sa hesabını kullanamaz.";
        }
    }

    private static IEnumerable<string> EmailErrors(IConfiguration configuration)
    {
        if (!string.Equals(configuration["Email:Mode"], "smtp", StringComparison.OrdinalIgnoreCase))
        {
            yield return "Email:Mode üretimde smtp olmalı.";
        }
    }

    private static IEnumerable<string> KeyErrors(IConfiguration configuration, string contentRoot)
    {
        if (!IsOutside(configuration["DataProtection:KeysPath"], contentRoot))
        {
            yield return "DataProtection:KeysPath yayın klasörünün dışında mutlak bir yol olmalı.";
        }

        if (!IsOutside(configuration["DataProtection:CertificatePath"], contentRoot))
        {
            yield return "DataProtection:CertificatePath yayın klasörünün dışında mutlak bir yol olmalı.";
        }

        if (string.IsNullOrWhiteSpace(configuration["DataProtection:CertificatePassword"]))
        {
            yield return "DataProtection:CertificatePassword zorunlu.";
        }
    }

    private static IEnumerable<string> DocumentErrors(IConfiguration configuration, string contentRoot)
    {
        if (!IsOutside(configuration[DocumentStorage.SettingName], contentRoot))
        {
            yield return $"{DocumentStorage.SettingName} yayın klasörünün dışında mutlak bir yol olmalı.";
        }
    }

    /// <summary>Anahtar yoksa operatör uçları kapalıdır; varsa tahmin edilemeyecek kadar uzun olmalı.</summary>
    private static IEnumerable<string> OperatorErrors(string? key)
    {
        if (!string.IsNullOrEmpty(key) && key.Length < OperatorKey.MinimumLength)
        {
            yield return $"{OperatorKey.SettingName} en az {OperatorKey.MinimumLength} karakter olmalı.";
        }
    }

    private static bool TryParse(string? connectionString, out SqlConnectionStringBuilder sql)
    {
        sql = new SqlConnectionStringBuilder();
        try
        {
            sql.ConnectionString = connectionString ?? string.Empty;
            return sql.ConnectionString.Length > 0;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsHttpsOrigin(string? value, out string host)
    {
        host = string.Empty;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || value != uri.GetLeftPart(UriPartial.Authority)
            || uri.UserInfo.Length > 0)
        {
            return false;
        }

        host = uri.Host;
        return true;
    }

    private static bool IsOutside(string? path, string contentRoot)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return false;
        }

        var relative = Path.GetRelativePath(contentRoot, path);
        return Path.IsPathRooted(relative)
            || relative == ".."
            || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
}
