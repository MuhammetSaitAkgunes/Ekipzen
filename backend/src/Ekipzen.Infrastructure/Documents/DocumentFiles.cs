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

    /// <summary>Dosya diskte yoksa <c>null</c>.</summary>
    public async Task<byte[]?> ReadAsync(Guid id, CancellationToken cancellationToken) =>
        File.Exists(PathOf(id))
            ? Protector(id).Unprotect(await File.ReadAllBytesAsync(PathOf(id), cancellationToken))
            : null;

    public void Delete(Guid id) => File.Delete(PathOf(id));

    private string PathOf(Guid id) => Path.Combine(TenantFolder, id.ToString("N"));

    private IDataProtector Protector(Guid id) =>
        dataProtection.CreateProtector("Ekipzen.Documents", $"{tenant.Id}", id.ToString("N"));
}
