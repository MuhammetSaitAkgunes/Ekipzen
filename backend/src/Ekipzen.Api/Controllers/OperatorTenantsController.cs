using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Tenancy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Firma kurulumu. Firma verisi uçlarından (<c>/api/firmalar/{id}</c>) bilerek ayrı adrestedir:
/// orada kişinin erişimi, burada operatörün anahtarı aranır.
/// </summary>
[ApiController]
[Route("api/operator/firmalar")]
[Authorize(AuthenticationSchemes = OperatorKey.Scheme)]
[EnableRateLimiting(AuthRateLimit.Policy)]
public sealed class OperatorTenantsController(ISender sender) : ControllerBase
{
    /// <remarks>Yarıda kalan kurulumu sürdürmek için aynı istek yeniden gönderilir.</remarks>
    [HttpPost]
    [ProducesResponseType<ProvisionTenantResult>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Provision(ProvisionTenantCommand command, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(command, cancellationToken));
}
