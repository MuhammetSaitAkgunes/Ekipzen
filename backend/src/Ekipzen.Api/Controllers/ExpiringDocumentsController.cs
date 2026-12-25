using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Expiry;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

[ApiController]
[Route(TenantRoute.List + "/belge-sureleri")]
public sealed class ExpiringDocumentsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Kişinin girebildiği bütün firmalarda süresi yaklaşan ve geçen belgeler. Okunamayan firma ötekileri düşürmez,
    /// <c>companies</c> içinde <c>available: false</c> görünür.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<ExpiringDocumentsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<ExpiringDocumentsDto> List(CancellationToken cancellationToken) =>
        sender.Send(new ListExpiringDocumentsQuery(), cancellationToken);
}
