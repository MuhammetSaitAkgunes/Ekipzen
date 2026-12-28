using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Documents;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>Çalışanların gönderdiği belgeler. Firma yetkilisi de müşavir de bakar ve karar verir.</summary>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class SubmissionsController(ISender sender) : ControllerBase
{
    private const string One = "personel/{personelId:int}/gelen-belgeler/{gonderiId:int}";

    /// <summary>Bütün firmada karar bekleyenler, en eskisi önce.</summary>
    [HttpGet("gelen-belgeler")]
    [ProducesResponseType<IReadOnlyList<PendingSubmissionDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PendingSubmissionDto>> List(CancellationToken cancellationToken) =>
        sender.Send(new ListPendingSubmissionsQuery(), cancellationToken);

    [HttpGet(One + "/dosya")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<FileContentResult> Download(int personelId, int gonderiId, CancellationToken cancellationToken) =>
        this.Attachment(await sender.Send(new OpenSubmissionQuery(personelId, gonderiId), cancellationToken));

    /// <summary>Belgeyi özlük arşivine alır; tür ve son tarih burada düzeltilebilir.</summary>
    [HttpPost(One + "/kabul")]
    [ProducesResponseType<DocumentSubmissionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<DocumentSubmissionDto> Accept(
        int personelId, int gonderiId, AcceptSubmissionRequest request, CancellationToken cancellationToken) =>
        sender.Send(new AcceptSubmissionCommand(personelId, gonderiId, request.Document), cancellationToken);

    /// <summary>Belge arşive girmez; yazılan nedeni çalışan okur.</summary>
    [HttpPost(One + "/ret")]
    [ProducesResponseType<DocumentSubmissionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<DocumentSubmissionDto> Reject(
        int personelId, int gonderiId, RejectSubmissionRequest request, CancellationToken cancellationToken) =>
        sender.Send(new RejectSubmissionCommand(personelId, gonderiId, request.Message), cancellationToken);
}

public sealed record AcceptSubmissionRequest(DocumentDetails Document);

public sealed record RejectSubmissionRequest(string? Message)
{
    /// <summary>Çerçeve, ayrıntılı düzeyde uç parametrelerini günlüğe yazar.</summary>
    public override string ToString() => nameof(RejectSubmissionRequest);
}
