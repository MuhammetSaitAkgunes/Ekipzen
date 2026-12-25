using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Documents;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>Zorunlu olup dosyada bulunmayan ya da süresi dolmuş belgeler, personel personel.</summary>
[ApiController]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DocumentGapsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Kişinin girebildiği bütün firmalar tek listede. Şu an okunamayan firma da <c>available: false</c> ile gelir.
    /// </summary>
    [HttpGet("api/eksik-belgeler")]
    [ProducesResponseType<AllGapsDto>(StatusCodes.Status200OK)]
    public Task<AllGapsDto> ListAll(CancellationToken cancellationToken) =>
        sender.Send(new ListAllGapsQuery(), cancellationToken);

    [HttpGet(TenantRoute.Prefix + "/eksik-belgeler")]
    [ProducesResponseType<CompanyGapsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public Task<CompanyGapsDto> List(CancellationToken cancellationToken) =>
        sender.Send(new ListCompanyGapsQuery(), cancellationToken);
}
