using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Personnel.Import;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Excel dosyasından toplu personel ekleme. Dosya sunucuda saklanmaz: her adımda yeniden gelir, bellekte
/// okunur ve istekle birlikte biter.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix + "/personel/aktarim")]
[RequestSizeLimit(MaxRequestBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes, MemoryBufferThreshold = MaxRequestBytes)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class EmployeeImportController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Sınırı az aşan dosya açıklamasıyla reddedilebilsin diye payı vardır. Bellek eşiği de aynıdır: çerçeve,
    /// eşiği aşan dosyayı sunucunun diskine yazar.
    /// </summary>
    private const int MaxRequestBytes = ImportLimits.FileBytes + (1024 * 1024);

    /// <summary>Dosyanın sütunları ve tanınan karşılıkları.</summary>
    [HttpPost("sutunlar")]
    [ProducesResponseType<ImportColumnsDto>(StatusCodes.Status200OK)]
    public async Task<ImportColumnsDto> Columns([FromForm] ImportFileForm form, CancellationToken cancellationToken) =>
        await sender.Send(
            new ReadImportColumnsQuery(await ReadAsync(form.File, cancellationToken), form.Sheet, form.HeaderRow),
            cancellationToken);

    /// <summary>Hangi satır eklenecek, hangisi hatalı, hangisi zaten kayıtlı. Hiçbir şey yazmaz.</summary>
    [HttpPost("onizleme")]
    [ProducesResponseType<EmployeeImportReport>(StatusCodes.Status200OK)]
    public async Task<EmployeeImportReport> Preview([FromForm] ImportForm form, CancellationToken cancellationToken) =>
        await sender.Send(
            new PreviewEmployeeImportQuery(await SelectionAsync(form, cancellationToken)), cancellationToken);

    /// <summary>Sağlam satırları ekler. Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir; kimse iki kez eklenmez.</summary>
    [HttpPost]
    [ProducesResponseType<EmployeeImportReport>(StatusCodes.Status200OK)]
    public async Task<EmployeeImportReport> Import([FromForm] ImportForm form, CancellationToken cancellationToken) =>
        await sender.Send(
            new ImportEmployeesCommand(form.RequestId, await SelectionAsync(form, cancellationToken)), cancellationToken);

    private static async Task<ImportSelection> SelectionAsync(ImportForm form, CancellationToken cancellationToken) =>
        new(await ReadAsync(form.File, cancellationToken), form.Sheet ?? string.Empty, form.HeaderRow ?? 0, form.Columns);

    private static async Task<byte[]> ReadAsync(IFormFile? file, CancellationToken cancellationToken)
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

public class ImportFileForm
{
    public IFormFile? File { get; init; }

    public string? Sheet { get; init; }

    public int? HeaderRow { get; init; }
}

public sealed class ImportForm : ImportFileForm
{
    /// <summary>Yalnız kaydederken gerekir.</summary>
    public Guid RequestId { get; init; }

    /// <summary>Formda <c>columns[3]=NationalId</c> biçiminde gelir.</summary>
    public Dictionary<int, ImportField> Columns { get; init; } = [];
}
