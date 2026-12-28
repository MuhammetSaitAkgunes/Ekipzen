using Ekipzen.Api.Hosting;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.PayrollFiles;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Müşavirin programına giden dosyalar. TC, ücret, engellilik derecesi ve ayrılış nedeni taşırlar: yalnız firma yetkilisi ve
/// müşavir indirir, dosya sunucuda saklanmaz, her indirme kayda geçer.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix + "/dosyalar")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class PayrollFilesController(ISender sender, PayrollFileFormats formats) : ControllerBase
{
    /// <summary>Seçilebilen dosya biçimleri.</summary>
    [HttpGet("bicimler")]
    [ProducesResponseType<IReadOnlyList<PayrollFileFormatDto>>(StatusCodes.Status200OK)]
    public IReadOnlyList<PayrollFileFormatDto> Formats() => formats.All;

    /// <summary>Personel dosyasına girebilecekler ve kimde neyin eksik olduğu.</summary>
    [HttpGet("personel")]
    [ProducesResponseType<IReadOnlyList<PayrollFilePersonDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PayrollFilePersonDto>> PreviewEmployees(
        [FromQuery] PreviewEmployeeFileQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);

    /// <summary>Personel dosyası.</summary>
    /// <remarks>GET değildir: her çağrı indirme kaydına bir satır yazar.</remarks>
    [HttpPost("personel")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadEmployees(DownloadEmployeeFileCommand command, CancellationToken cancellationToken)
    {
        var file = await sender.Send(command, cancellationToken);
        return this.Attachment(file.Content, file.FileName, file.ContentType);
    }

    /// <summary>Ay kapalı mı, puantaj dosyasına kimler girebilir ve kimde ne eksik.</summary>
    [HttpGet("puantaj")]
    [ProducesResponseType<TimesheetFilePreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<TimesheetFilePreviewDto> PreviewTimesheet(
        [FromQuery] PreviewTimesheetFileQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);

    /// <summary>Kapanmış ayın puantaj dosyası; ay kapalı değilse 409.</summary>
    [HttpPost("puantaj")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadTimesheet(DownloadTimesheetFileCommand command, CancellationToken cancellationToken)
    {
        var file = await sender.Send(command, cancellationToken);
        return this.Attachment(file.Content, file.FileName, file.ContentType);
    }

    /// <summary>Kimin hangi dosyayı ne zaman indirdiği; yalnız firma yetkilisi görür.</summary>
    [HttpGet("indirmeler")]
    [ProducesResponseType<PagedResult<PayrollFileDownloadDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<PagedResult<PayrollFileDownloadDto>> Downloads(
        [FromQuery] ListPayrollFileDownloadsQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);
}
