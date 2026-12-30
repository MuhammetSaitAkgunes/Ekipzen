using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Reminders;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Kendiliğinden giden hatırlatmaları başlatan istek. Uygulama boşta kalınca durduğu için içeride zamanlayıcı yoktur; istek her gün
/// dışarıdan gönderilir.
/// </summary>
[ApiController]
[Route("api/operator/hatirlatmalar")]
[Authorize(AuthenticationSchemes = OperatorKey.Scheme)]
[EnableRateLimiting(AuthRateLimit.Policy)]
public sealed class OperatorRemindersController(ISender sender, IHostEnvironment environment) : ControllerBase
{
    /// <remarks>
    /// Yinelenebilir, kimse aynı haberi ikinci kez almaz. <c>completed: false</c> ise yeniden gönderilir.
    /// </remarks>
    /// <param name="today">Yalnız geliştirme ortamında: istek o gün gelmiş sayılır. Yayında reddedilir.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    [HttpPost]
    [ProducesResponseType<SendAutomaticRemindersResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SendAutomaticRemindersResult>> SendDue(
        [FromQuery(Name = "gun")] DateOnly? today, CancellationToken cancellationToken)
    {
        if (today is not null && !environment.IsDevelopment())
        {
            return Problem(title: "Gün yalnız geliştirme ortamında seçilebilir.", statusCode: StatusCodes.Status400BadRequest);
        }

        return await sender.Send(new SendAutomaticRemindersCommand(today), cancellationToken);
    }
}
