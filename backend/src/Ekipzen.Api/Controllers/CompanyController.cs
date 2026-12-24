using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Access;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

[ApiController]
[Route(TenantRoute.Prefix)]
public sealed class CompanyController(ISender sender) : ControllerBase
{
    /// <summary>Adresteki firmanın adı ve kişinin oradaki rolü.</summary>
    [HttpGet]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public Task<CompanyDto> Get(CancellationToken cancellationToken) =>
        sender.Send(new GetCompanyQuery(), cancellationToken);
}
