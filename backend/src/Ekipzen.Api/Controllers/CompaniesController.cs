using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Access;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

[ApiController]
[Route(TenantRoute.List)]
public sealed class CompaniesController(ISender sender) : ControllerBase
{
    /// <summary>Kişinin girebildiği firmalar. Şu an açılamayan firma da <c>available: false</c> ile listededir.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CompanyListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IReadOnlyList<CompanyListItemDto>> List(CancellationToken cancellationToken) =>
        sender.Send(new ListCompaniesQuery(), cancellationToken);
}
