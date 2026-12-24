using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ekipzen.Api.Controllers;

/// <summary>Kişinin kendi başına çözemediği hesap işleri.</summary>
[ApiController]
[Route("api/operator/kisiler")]
[Authorize(AuthenticationSchemes = OperatorKey.Scheme)]
[EnableRateLimiting(AuthRateLimit.Policy)]
public sealed class OperatorUsersController(ISender sender) : ControllerBase
{
    /// <remarks>Telefonunu kaybeden kişi için. Tekrarlanabilir. Önce kişinin kimliği doğrulanır (README).</remarks>
    [HttpPost("iki-adimli-giris/sifirla")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetTwoFactor(ResetTwoFactorCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }
}
