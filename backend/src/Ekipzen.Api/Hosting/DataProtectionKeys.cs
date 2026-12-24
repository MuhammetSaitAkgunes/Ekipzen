using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;

namespace Ekipzen.Api.Hosting;

/// <summary>
/// Data Protection anahtarlarının kalıcı klasörü. Anahtarlar bellekte kalsaydı uygulama her
/// yeniden başladığında gönderilmiş davet bağlantıları bozulurdu.
/// </summary>
public static class DataProtectionKeys
{
    private const int MinimumRsaBits = 2048;

    public static void AddPersistentKeys(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        var folder = new DirectoryInfo(Path.Combine(
            builder.Environment.ContentRootPath,
            configuration["DataProtection:KeysPath"]
            ?? throw new InvalidOperationException("DataProtection:KeysPath tanımlı değil.")));

        // Sabit ad: yayın klasörünün yolu değişse de eski anahtarlar geçerli kalır.
        var protection = builder.Services.AddDataProtection()
            .SetApplicationName("Ekipzen")
            .PersistKeysToFileSystem(folder);

        if (builder.Environment.IsDevelopment())
        {
            return;
        }

        // Klasör yanlış yazılmışsa sessizce boş bir klasör açmak bütün eski anahtarları kaybettirir.
        if (!folder.Exists)
        {
            throw new InvalidOperationException("DataProtection:KeysPath klasörü yok; kısıtlı izinlerle önceden açın.");
        }

        protection.ProtectKeysWithCertificate(LoadCertificate(configuration));
    }

    private static X509Certificate2 LoadCertificate(IConfiguration configuration)
    {
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(
            configuration["DataProtection:CertificatePath"]!,
            configuration["DataProtection:CertificatePassword"],
            X509KeyStorageFlags.EphemeralKeySet);

        // Bitiş tarihi bilerek denetlenmez: süresi dolan sertifika eski anahtarları hâlâ açar,
        // reddetmek ise uygulamayı o gün durdururdu.
        using var key = certificate.GetRSAPrivateKey();
        if (key is null || key.KeySize < MinimumRsaBits)
        {
            certificate.Dispose();
            throw new InvalidOperationException(
                $"DataProtection sertifikası özel anahtarlı ve en az {MinimumRsaBits} bit RSA olmalı.");
        }

        return certificate;
    }
}
