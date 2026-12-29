using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Leave;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Çalışanın kendi kaydı. Hangi personel olduğu istekten değil erişim kaydından gelir; bu uçlara personel numarası
/// eklenmez.
/// </summary>
[ApiController]
[Route(TenantRoute.SelfPrefix)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class SelfController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<MyProfileDto>(StatusCodes.Status200OK)]
    public Task<MyProfileDto> Get(CancellationToken cancellationToken) =>
        sender.Send(new GetMyProfileQuery(), cancellationToken);

    [HttpGet("izin-turleri")]
    [ProducesResponseType<IReadOnlyList<LeaveTypeDto>>(StatusCodes.Status200OK)]
    public IReadOnlyList<LeaveTypeDto> LeaveTypes() =>
        [.. LeaveCatalog.Types.Select(t => new LeaveTypeDto(t.Code, t.Name, t.Pay, t.IsAnnual))];

    [HttpGet("izinler")]
    [ProducesResponseType<MyLeavesDto>(StatusCodes.Status200OK)]
    public Task<MyLeavesDto> Leaves(CancellationToken cancellationToken) =>
        sender.Send(new GetMyLeavesQuery(), cancellationToken);

    /// <summary>İzin ister; kararı firma verir. Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir.</summary>
    [HttpPost("izinler")]
    [ProducesResponseType<MyLeaveDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<MyLeaveDto> RequestLeave(CreateLeaveRequest request, CancellationToken cancellationToken) =>
        sender.Send(new RequestMyLeaveCommand(request.RequestId, request.Leave), cancellationToken);

    [HttpPost("izinler/{izinId:int}/geri-al")]
    [ProducesResponseType<MyLeaveDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<MyLeaveDto> TakeBackLeave(int izinId, TakeBackLeaveRequest request, CancellationToken cancellationToken) =>
        sender.Send(new TakeBackMyLeaveCommand(izinId, request.Version), cancellationToken);

    /// <summary>Çalışanın gördüğü ya da gönderebildiği türler, kategorileriyle. Ötekilerin adı bile gelmez.</summary>
    [HttpGet("belge-turleri")]
    [ProducesResponseType<IReadOnlyList<MyDocumentTypeDto>>(StatusCodes.Status200OK)]
    public IReadOnlyList<MyDocumentTypeDto> DocumentTypes() =>
        [.. DocumentCatalog.Categories.SelectMany(c => c.Types)
            .Where(t => t.ForEmployee != EmployeeDocumentUse.None)
            .Select(t => new MyDocumentTypeDto(t.Code, t.Name, t.HasExpiry, t.EmployeeCanSend))];

    [HttpGet("belgeler")]
    [ProducesResponseType<MyDocumentsDto>(StatusCodes.Status200OK)]
    public Task<MyDocumentsDto> Documents(CancellationToken cancellationToken) =>
        sender.Send(new GetMyDocumentsQuery(), cancellationToken);

    /// <summary>Belge gönderir; firma kabul edince arşive girer. Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir.</summary>
    /// <remarks>Dosya bellekte tutulur: çerçeve, eşiği aşan dosyayı sunucunun geçici klasörüne şifresiz yazardı.</remarks>
    [HttpPost("belgeler")]
    [RequestSizeLimit(DocumentsController.MaxRequestBytes)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = DocumentsController.MaxRequestBytes,
        MemoryBufferThreshold = DocumentsController.MaxRequestBytes)]
    [ProducesResponseType<MySubmissionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<MySubmissionDto> SendDocument([FromForm] UploadDocumentForm form, CancellationToken cancellationToken)
    {
        var (details, file) = await form.ReadAsync(cancellationToken);
        return await sender.Send(new SendMyDocumentCommand(form.RequestId, details, file), cancellationToken);
    }

    /// <summary>Karar verilmemiş belgeden vazgeçer; dosyası silinir.</summary>
    [HttpPost("belgeler/{gonderiId:int}/geri-al")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TakeBackDocument(int gonderiId, CancellationToken cancellationToken)
    {
        await sender.Send(new TakeBackMyDocumentCommand(gonderiId), cancellationToken);
        return NoContent();
    }

    /// <summary>Kendi gönderdiği dosya.</summary>
    [HttpGet("belgeler/{gonderiId:int}/dosya")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<FileContentResult> DownloadSubmission(int gonderiId, CancellationToken cancellationToken) =>
        this.Attachment(await sender.Send(new OpenMySubmissionQuery(gonderiId), cancellationToken));

    /// <summary>Firmanın dosyasındaki, türü çalışana açık bir belge.</summary>
    [HttpGet("dosyam/{belgeId:int}/dosya")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<FileContentResult> DownloadFiled(int belgeId, CancellationToken cancellationToken) =>
        this.Attachment(await sender.Send(new OpenMyFiledDocumentQuery(belgeId), cancellationToken));

    /// <summary>Müşavirin onayladığı aylar. Onay düşerse ay listeden çıkar.</summary>
    [HttpGet("bordrolar")]
    [ProducesResponseType<IReadOnlyList<MyPayslipMonthDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<MyPayslipMonthDto>> Payslips(CancellationToken cancellationToken) =>
        sender.Send(new ListMyPayslipsQuery(), cancellationToken);

    /// <summary>Kendi bordrosu, kalem kalem. Ay ilk günüyle yazılır: <c>2026-11-01</c>.</summary>
    [HttpGet("bordrolar/{ay}")]
    [ProducesResponseType<MyPayslipDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<MyPayslipDto> Payslip(DateOnly ay, CancellationToken cancellationToken) =>
        sender.Send(new GetMyPayslipQuery(ay), cancellationToken);
}

/// <param name="Version">Talep okunurken gelen değer.</param>
public sealed record TakeBackLeaveRequest(byte[] Version);

/// <param name="CanSend">Bu türü çalışan gönderebilir; değilse yalnız firmanın eklediğini görür.</param>
public sealed record MyDocumentTypeDto(string Code, string Name, bool HasExpiry, bool CanSend);
