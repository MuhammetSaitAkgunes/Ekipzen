using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Access;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ekipzen.Api.Controllers;

/// <summary>Personelin kendi girişi. İki rol de görür; yalnız firma yetkilisi açar ve kapatır.</summary>
[ApiController]
[Route(TenantRoute.Prefix + "/personel/{personelId:int}/giris")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class EmployeeLoginController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<EmployeeLoginDto>(StatusCodes.Status200OK)]
    public Task<EmployeeLoginDto> Get(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new GetEmployeeLoginQuery(personelId), cancellationToken);

    /// <summary>Girişi açar ve e-posta gönderir. Kaybolan ya da süresi dolan davet için aynı istek yinelenir.</summary>
    [HttpPost]
    [EnableRateLimiting(AuthRateLimit.Policy)]
    [ProducesResponseType<EmployeeLoginDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeLoginDto> Invite(int personelId, InviteEmployeeBody body, CancellationToken cancellationToken) =>
        sender.Send(new InviteEmployeeCommand(personelId, body.Email), cancellationToken);

    /// <summary>Kişinin sonraki isteği reddedilir.</summary>
    [HttpPost("kapat")]
    [ProducesResponseType<EmployeeLoginDto>(StatusCodes.Status200OK)]
    public Task<EmployeeLoginDto> Close(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new CloseEmployeeLoginCommand(personelId), cancellationToken);
}

public sealed record InviteEmployeeBody(string? Email)
{
    public override string ToString() => nameof(InviteEmployeeBody);
}
