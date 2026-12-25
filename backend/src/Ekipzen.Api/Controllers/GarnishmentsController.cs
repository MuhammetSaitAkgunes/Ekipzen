using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Garnishments;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Bir personelin icra kayıtları. Firma yetkilisi de müşavir de görür ve düzeltir; silme yoktur, biten
/// dosya kapanır.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix + "/personel/{personelId:int}/icra")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class GarnishmentsController(ISender sender) : ControllerBase
{
    /// <summary>Önce kapanmamışlar kesinti sırasıyla, sonra kapananlar.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<GarnishmentDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<GarnishmentDto>> List(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new ListGarnishmentsQuery(personelId), cancellationToken);

    /// <summary>Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir; ikinci bir kayıt açılmaz.</summary>
    [HttpPost]
    [ProducesResponseType<GarnishmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<GarnishmentDto> Create(
        int personelId, CreateGarnishmentRequest request, CancellationToken cancellationToken) =>
        sender.Send(new CreateGarnishmentCommand(personelId, request.RequestId, request.Garnishment), cancellationToken);

    [HttpPut("{icraId:int}")]
    [ProducesResponseType<GarnishmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<GarnishmentDto> Update(
        int personelId, int icraId, UpdateGarnishmentRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new UpdateGarnishmentCommand(personelId, icraId, request.Version, request.Garnishment), cancellationToken);

    /// <summary>Kapanmamış dosyaların kesinti sırasını bütün olarak yazar.</summary>
    [HttpPut("sira")]
    [ProducesResponseType<IReadOnlyList<GarnishmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IReadOnlyList<GarnishmentDto>> Reorder(
        int personelId, ReorderGarnishmentsRequest request, CancellationToken cancellationToken) =>
        sender.Send(new ReorderGarnishmentsCommand(personelId, request.Seen, request.Wanted), cancellationToken);
}

/// <param name="RequestId">Formla birlikte üretilir, yeniden göndermede değişmez.</param>
/// <param name="Garnishment">Kaydın alanları.</param>
public sealed record CreateGarnishmentRequest(Guid RequestId, GarnishmentCard Garnishment);

/// <param name="Version">Kayıt okunurken gelen değer.</param>
/// <param name="Garnishment">Kaydın yeni hali.</param>
public sealed record UpdateGarnishmentRequest(byte[] Version, GarnishmentCard Garnishment);

/// <param name="Seen">Ekranda görünen sıra.</param>
/// <param name="Wanted">Aynı dosyalar, istenen sırayla.</param>
public sealed record ReorderGarnishmentsRequest(IReadOnlyList<int> Seen, IReadOnlyList<int> Wanted);
