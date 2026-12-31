using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Excel dosyasından toplu personel ekleme ve kayıtlıların boş bilgilerini tamamlama. Dosya sunucuda saklanmaz: her adımda yeniden gelir, bellekte
/// okunur ve istekle birlikte biter.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix + "/personel/aktarim")]
[RequestSizeLimit(ImportUpload.MaxRequestBytes)]
[RequestFormLimits(
    MultipartBodyLengthLimit = ImportUpload.MaxRequestBytes, MemoryBufferThreshold = ImportUpload.MaxRequestBytes)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class EmployeeImportController(ISender sender) : ControllerBase
{
    /// <summary>Dosyanın sütunları ve tanınan karşılıkları.</summary>
    [HttpPost("sutunlar")]
    [ProducesResponseType<ImportColumnsDto>(StatusCodes.Status200OK)]
    public async Task<ImportColumnsDto> Columns([FromForm] ImportFileForm form, CancellationToken cancellationToken) =>
        await sender.Send(
            new ReadImportColumnsQuery(await ImportUpload.ReadAsync(form.File, cancellationToken), form.Sheet, form.HeaderRow),
            cancellationToken);

    /// <summary>Kim eklenecek, kimin kartında ne tamamlanacak, hangi ücret yazılacak, hangi satır hatalı. Hiçbir şey yazmaz.</summary>
    [HttpPost("onizleme")]
    [ProducesResponseType<EmployeeImportReport>(StatusCodes.Status200OK)]
    public async Task<EmployeeImportReport> Preview([FromForm] ImportForm form, CancellationToken cancellationToken) =>
        await sender.Send(
            new PreviewEmployeeImportQuery(await SelectionAsync(form, cancellationToken)), cancellationToken);

    /// <summary>Sağlam satırları ekler ve tamamlar. Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir; kimse iki kez eklenmez.</summary>
    [HttpPost]
    [ProducesResponseType<EmployeeImportReport>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<EmployeeImportReport> Import([FromForm] ImportForm form, CancellationToken cancellationToken) =>
        await sender.Send(
            new ImportEmployeesCommand(form.RequestId, await SelectionAsync(form, cancellationToken)), cancellationToken);

    private static async Task<ImportSelection> SelectionAsync(ImportForm form, CancellationToken cancellationToken) =>
        new(await ImportUpload.ReadAsync(form.File, cancellationToken), form.Sheet ?? string.Empty, form.HeaderRow ?? 0, form.Columns)
        {
            Choices = form.Choices(),
        };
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

    /// <summary>Dosyadaki ücretin geçerli olduğu ilk ay; ücret alınıyorsa kaydederken gerekir.</summary>
    public DateOnly? WageFrom { get; init; }

    /// <summary>Tek sütundaki adın kaç kelimesi soyad, satıra göre: <c>surnameWords[5]=2</c>. Yazılmayanda son kelimedir.</summary>
    public Dictionary<int, int> SurnameWords { get; init; } = [];

    /// <summary>Bu ve sonraki dördü, dosyada yazmayan herkese uygulanır.</summary>
    public WorkType? WorkType { get; init; }

    public InsuranceStatus? Insurance { get; init; }

    public string? Incentive { get; init; }

    public DisabilityDegree? Disability { get; init; }

    public bool? AppliesMinimumWageExemption { get; init; }

    public ImportChoices Choices() => new()
    {
        WageFrom = WageFrom,
        SurnameWords = SurnameWords,
        WorkType = WorkType,
        Status = new PayrollStatusValues(Insurance, Incentive, Disability, AppliesMinimumWageExemption),
    };
}
