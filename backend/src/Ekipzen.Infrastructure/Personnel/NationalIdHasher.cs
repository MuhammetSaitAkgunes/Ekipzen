using System.Security.Cryptography;
using System.Text;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Personnel;

/// <summary>
/// TC kimlik numarasının anahtarlı özeti. Anahtarsız özet yetmezdi: olası numaralar tek tek denenebilir.
/// Anahtar firmanın veritabanında şifreli durur, ilk numara yazılırken üretilir. Ayrı bir gizli ayar değildir:
/// kaybolması ya da değişmesi numaraları açan Data Protection anahtarlarından ayrı bir risk olurdu.
/// </summary>
public sealed class NationalIdHasher(TenantDbContext db, PersonalDataProtector protector)
{
    private const int KeyBytes = 32;

    private byte[]? _key;

    /// <summary>Anahtar yoksa üretip hemen kaydeder; bağlamda bekleyen başka değişiklik varken çağrılmaz.</summary>
    public async Task<byte[]> HashAsync(string nationalId, CancellationToken cancellationToken)
    {
        _key ??= await ReadKeyAsync(cancellationToken) ?? await CreateKeyAsync(cancellationToken);
        return Hash(_key, nationalId);
    }

    /// <summary>Firmada hiç numara yazılmamışsa <c>null</c>: aranan numara da kayıtlı değildir.</summary>
    public async Task<byte[]?> FindHashAsync(string nationalId, CancellationToken cancellationToken)
    {
        _key ??= await ReadKeyAsync(cancellationToken);
        return _key is null ? null : Hash(_key, nationalId);
    }

    private static byte[] Hash(byte[] key, string nationalId) =>
        HMACSHA256.HashData(key, Encoding.ASCII.GetBytes(nationalId));

    /// <summary>Firmada hiç numara yazılmamışsa <c>null</c>.</summary>
    private async Task<byte[]?> ReadKeyAsync(CancellationToken cancellationToken)
    {
        if (await FindKeyAsync(cancellationToken) is { } key)
        {
            return key;
        }

        if (!await db.Set<Employee>().AnyAsync(e => e.NationalIdHash != null, cancellationToken))
        {
            return null;
        }

        // İlk numara iki okumanın arasında yazılmış olabilir; anahtar her zaman karttan önce yazılır.
        return await FindKeyAsync(cancellationToken) ?? throw new InvalidOperationException(
            "Firmanın TC özet anahtarı kayıp. Yenisi üretilmedi: eski kartları tanımaz, aynı kişi ikinci kez kaydedilirdi.");
    }

    private async Task<byte[]?> FindKeyAsync(CancellationToken cancellationToken)
    {
        var stored = await db.Set<NationalIdKey>().Select(k => k.ProtectedKey).SingleOrDefaultAsync(cancellationToken);
        return stored is null ? null : Convert.FromBase64String(protector.Unprotect(stored, nameof(NationalIdKey))!);
    }

    private async Task<byte[]> CreateKeyAsync(CancellationToken cancellationToken)
    {
        var key = RandomNumberGenerator.GetBytes(KeyBytes);
        var row = db.Add(new NationalIdKey
        {
            ProtectedKey = protector.Protect(Convert.ToBase64String(key), nameof(NationalIdKey))!,
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return key;
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            // Firmanın ilk iki personeli aynı anda kaydediliyor; önce yazılan anahtar geçerlidir.
            row.State = EntityState.Detached;
            return (await ReadKeyAsync(cancellationToken))!;
        }
    }
}
