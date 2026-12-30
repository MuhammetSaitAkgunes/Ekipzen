using System.Globalization;
using Ekipzen.Application.Common;
using Microsoft.AspNetCore.DataProtection;

namespace Ekipzen.Infrastructure.Documents;

/// <summary>
/// Belgelerin diskteki şifreli dosyaları: firma başına klasör, dosya başına rastgele ad. Yol yalnız numaralardan
/// kurulur, dışarıdan gelen hiçbir metin girmez. Şifre firmaya ve dosyanın adına bağlıdır; dosyalar yer
/// değiştirirse açılmaz.
/// </summary>
/// <remarks>Data Protection içeriği bütün olarak şifreler; dosya bu yüzden bellekte tutulur ve boyutu sınırlıdır.</remarks>
public sealed class DocumentFiles(
    DocumentStorageFolder root, IDataProtectionProvider dataProtection, ICurrentTenant tenant)
{
    private string TenantFolder => Path.Combine(root.Path, tenant.Id.ToString(CultureInfo.InvariantCulture));

    /// <summary>Yarıda kesilirse geriye dosya bırakmaz.</summary>
    /// <returns>Dosyanın numarası; belgenin kaydına yazılır.</returns>
    public async Task<Guid> WriteAsync(byte[] content, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        Directory.CreateDirectory(TenantFolder);
        try
        {
            await using var file = new FileStream(PathOf(id), FileMode.CreateNew, FileAccess.Write);
            await file.WriteAsync(Protector(id).Protect(content), cancellationToken);

            // Kaydı yazılmış belgenin dosyası, elektrik kesilse de diskte olmalı.
            file.Flush(flushToDisk: true);
            return id;
        }
        catch
        {
            Delete(id);
            throw;
        }
    }

    /// <summary>
    /// Dosya diskte yoksa <c>null</c>. İçeriği dışarı verecek olan bunu değil <see cref="DocumentOpener"/>'ı kullanır;
    /// kimin açtığını o yazar.
    /// </summary>
    public async Task<byte[]?> ReadAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return Protector(id).Unprotect(await File.ReadAllBytesAsync(PathOf(id), cancellationToken));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // Önceden var mı diye bakmak yetmez: süresi dolan belgenin dosyası bakıştan sonra da kaldırılabilir.
            return null;
        }
    }

    /// <summary>Yinelenen gönderimin aynı dosyayı taşıyıp taşımadığı; içerik dışarı çıkmaz.</summary>
    public async Task<bool> MatchesAsync(Guid id, byte[] content, CancellationToken cancellationToken) =>
        (await ReadAsync(id, cancellationToken)).AsSpan().SequenceEqual(content);

    public void Delete(Guid id) => File.Delete(PathOf(id));

    /// <summary>Verilenlerden diskte duranlar. Dosya başına değil, klasöre bir kez bakar.</summary>
    /// <exception cref="DirectoryNotFoundException">Firmanın klasörü yok; disk bağlı değildir.</exception>
    public HashSet<Guid> FindExisting(IEnumerable<Guid> ids)
    {
        var names = Directory.EnumerateFileSystemEntries(TenantFolder).Select(Path.GetFileName).ToHashSet();
        return [.. ids.Where(id => names.Contains(NameOf(id)))];
    }

    private string PathOf(Guid id) => Path.Combine(TenantFolder, NameOf(id));

    private static string NameOf(Guid id) => id.ToString("N");

    private IDataProtector Protector(Guid id) =>
        dataProtection.CreateProtector("Ekipzen.Documents", $"{tenant.Id}", NameOf(id));
}
