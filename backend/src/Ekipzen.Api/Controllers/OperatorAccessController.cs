using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Access;
using Ekipzen.Domain.Platform;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ekipzen.Api.Controllers;

/// <summary>Firmaya erişim açma ve kapama. Firma yetkilisi de müşavir de bunu kendisi yapamaz.</summary>
[ApiController]
[Route("api/operator/firmalar/{firmaId:int}/erisimler")]
[Authorize(AuthenticationSchemes = OperatorKey.Scheme)]
[EnableRateLimiting(AuthRateLimit.Policy)]
public sealed class OperatorAccessController(ISender sender) : ControllerBase
{
    /// <remarks>Süresi dolan daveti yenilemek için aynı istek yeniden gönderilir.</remarks>
    [HttpPost]
    [ProducesResponseType<GrantAccessResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<GrantAccessResult> Grant(int firmaId, GrantAccessBody body, CancellationToken cancellationToken) =>
        sender.Send(
            new GrantAccessCommand(
                firmaId, body.Name, body.Email, body.Role, body.ConsentGivenBy, body.ConsentDate),
            cancellationToken);

    /// <remarks>E-posta adreste değil gövdededir; erişim günlüğüne kişisel veri düşmesin.</remarks>
    [HttpPost("kapat")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(int firmaId, RevokeAccessBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new RevokeAccessCommand(firmaId, body.Email), cancellationToken);
        return NoContent();
    }
}

public sealed record GrantAccessBody(
    string Name, string Email, AccessRole? Role, string? ConsentGivenBy, DateOnly? ConsentDate);

public sealed record RevokeAccessBody(string Email);
