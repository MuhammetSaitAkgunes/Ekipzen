using Ekipzen.Api.Hosting;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Documents;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Özlük belgelerini kimin ne zaman açtığı. Yalnız firma yetkilisi okur; kaydı yazan, değiştiren ya da silen bir uç
/// yoktur ve eklenmez.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix + "/belge-erisimleri")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class DocumentOpeningsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<DocumentOpeningDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<DocumentOpeningDto>> List(
        [FromQuery] ListDocumentOpeningsQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);
}
