using Ekipzen.Api.Hosting;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Retention;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Belgelerin saklama süresi. Süresi dolan yalnız listelenir, kendiliğinden hiçbir şey silinmez. Hepsi yalnız firma
/// yetkilisine açıktır.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class RetentionController(ISender sender) : ControllerBase
{
    private const string Root = "saklama-suresi";

    /// <summary>Firmanın süresi, kimin ne zaman değiştirdiği ve yasal alt sınırlar.</summary>
    [HttpGet(Root)]
    [ProducesResponseType<RetentionSettingDto>(StatusCodes.Status200OK)]
    public Task<RetentionSettingDto> Read(CancellationToken cancellationToken) =>
        sender.Send(new GetRetentionSettingQuery(), cancellationToken);

    [HttpPut(Root)]
    [ProducesResponseType<RetentionSettingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<RetentionSettingDto> Save(SaveRetentionSettingCommand command, CancellationToken cancellationToken) =>
        sender.Send(command, cancellationToken);

    /// <summary>Saklama süresi dolan belgeler, kişi kişi.</summary>
    [HttpGet(Root + "/dolanlar")]
    [ProducesResponseType<PagedResult<ExpiredPersonDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<ExpiredPersonDto>> Expired(
        [FromQuery] ListExpiredDocumentsQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);

    /// <summary>Neyin, kimin onayıyla, ne zaman silindiği.</summary>
    [HttpGet(Root + "/silinenler")]
    [ProducesResponseType<PagedResult<ErasureDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<ErasureDto>> Erasures([FromQuery] ListErasuresQuery query, CancellationToken cancellationToken) =>
        sender.Send(query, cancellationToken);

    /// <summary>Kişinin seçilen belgelerini kalıcı olarak siler. Geri alınamaz; ya hepsi silinir ya hiçbiri.</summary>
    /// <remarks>Yanıt ulaşmazsa aynı istek yinelenir.</remarks>
    [HttpPost("personel/{personelId:int}/" + Root + "/sil")]
    [ProducesResponseType<ErasureResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ErasureResultDto> Erase(int personelId, EraseDocumentsRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new EraseDocumentsCommand(personelId, request.Documents, request.Submissions, request.ConfirmedPermanent), cancellationToken);

    /// <summary>Onayı yazılmış ama dosyası diskten kaldırılamamış silmeleri tamamlar.</summary>
    [HttpPost(Root + "/tamamla")]
    [ProducesResponseType<ErasureResultDto>(StatusCodes.Status200OK)]
    public Task<ErasureResultDto> Finish(CancellationToken cancellationToken) =>
        sender.Send(new FinishErasuresCommand(), cancellationToken);
}

/// <param name="Documents">Arşivdeki belgeler, listede gelen sürümleriyle.</param>
/// <param name="Submissions">Arşive girmemiş gönderiler, listede gelen halleriyle.</param>
/// <param name="ConfirmedPermanent">Geri gelmeyeceği uyarısının ayrıca onayı.</param>
public sealed record EraseDocumentsRequest(
    IReadOnlyList<SeenDocument> Documents, IReadOnlyList<SeenSubmission> Submissions, bool ConfirmedPermanent);
