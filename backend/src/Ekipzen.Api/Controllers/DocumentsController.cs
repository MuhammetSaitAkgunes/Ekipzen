using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Documents;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Personelin özlük belgeleri. Firma yetkilisi de müşavir de yükler, düzeltir ve geri çeker; buradan silme yoktur.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix + "/personel/{personelId:int}/belgeler")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class DocumentsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// İsteğin sınırı belgeninkinden büyüktür: biraz büyük dosya, bağlantı kesilmeden anlaşılır bir yanıt alır.
    /// </summary>
    internal const int MaxRequestBytes = 2 * UploadedFile.MaxBytes;

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmployeeDocumentDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<EmployeeDocumentDto>> List(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new ListDocumentsQuery(personelId), cancellationToken);

    /// <summary>Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir; ikinci bir belge açılmaz.</summary>
    /// <remarks>Dosya bellekte tutulur: çerçeve, eşiği aşan dosyayı sunucunun geçici klasörüne şifresiz yazardı.</remarks>
    [HttpPost]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes, MemoryBufferThreshold = MaxRequestBytes)]
    [ProducesResponseType<EmployeeDocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<EmployeeDocumentDto> Upload(
        int personelId, [FromForm] UploadDocumentForm form, CancellationToken cancellationToken)
    {
        var (details, file) = await form.ReadAsync(cancellationToken);
        return await sender.Send(
            new UploadDocumentCommand(personelId, form.RequestId, details, file), cancellationToken);
    }

    [HttpPut("{belgeId:int}")]
    [ProducesResponseType<EmployeeDocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeDocumentDto> Update(
        int personelId, int belgeId, UpdateDocumentRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new UpdateDocumentCommand(personelId, belgeId, request.Version, request.Document), cancellationToken);

    /// <summary>Belge listeden düşer ve açılamaz; kaydı, nedeni ve dosyası kalır.</summary>
    [HttpPost("{belgeId:int}/geri-cek")]
    [ProducesResponseType<EmployeeDocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeDocumentDto> Withdraw(
        int personelId, int belgeId, WithdrawDocumentRequest request, CancellationToken cancellationToken) =>
        sender.Send(new WithdrawDocumentCommand(personelId, belgeId, request.Reason), cancellationToken);

    [HttpGet("{belgeId:int}/dosya")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<FileContentResult> Download(int personelId, int belgeId, CancellationToken cancellationToken) =>
        this.Attachment(await sender.Send(new OpenDocumentQuery(personelId, belgeId), cancellationToken));
}

/// <summary>Dosyayla birlikte gelen form (<c>multipart/form-data</c>).</summary>
public sealed class UploadDocumentForm
{
    public Guid RequestId { get; init; }

    public string? Type { get; init; }

    public DateOnly? ExpiresOn { get; init; }

    public string? Description { get; init; }

    public required IFormFile File { get; init; }

    public async Task<(DocumentDetails Details, UploadedFile File)> ReadAsync(CancellationToken cancellationToken)
    {
        var content = new byte[File.Length];
        await using var stream = File.OpenReadStream();
        await stream.ReadExactlyAsync(content, cancellationToken);
        return (
            new DocumentDetails { Type = Type, ExpiresOn = ExpiresOn, Description = Description },
            new UploadedFile(File.FileName, content));
    }
}

/// <param name="Version">Belge okunurken gelen değer.</param>
public sealed record UpdateDocumentRequest(byte[] Version, DocumentDetails Document);

public sealed record WithdrawDocumentRequest(string? Reason)
{
    /// <summary>Çerçeve, ayrıntılı düzeyde uç parametrelerini günlüğe yazar.</summary>
    public override string ToString() => nameof(WithdrawDocumentRequest);
}
