using Ekipzen.Application.Features.Personnel.Import;

namespace Ekipzen.Api.Hosting;

/// <summary>Sunucuda saklanmadan okunan dosyaların yüklenme biçimi.</summary>
public static class ImportUpload
{
    /// <summary>
    /// Sınırı az aşan dosya açıklamasıyla reddedilebilsin diye payı vardır. Bellek eşiği de aynıdır: çerçeve,
    /// eşiği aşan dosyayı sunucunun diskine yazar.
    /// </summary>
    public const int MaxRequestBytes = ImportLimits.FileBytes + (1024 * 1024);

    /// <returns>Dosya gelmemişse boş; hatayı doğrulama söyler.</returns>
    public static async Task<byte[]> ReadAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return [];
        }

        using var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }
}
