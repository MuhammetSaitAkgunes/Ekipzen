using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Expiry;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Bildirim gönderimini başlatan istek. Uygulama boşta kalınca durduğu için içeride zamanlayıcı yoktur; istek her gün
/// dışarıdan gönderilir.
/// </summary>
[ApiController]
[Route("api/operator/bildirimler")]
[Authorize(AuthenticationSchemes = OperatorKey.Scheme)]
[EnableRateLimiting(AuthRateLimit.Policy)]
public sealed class OperatorRemindersController(ISender sender) : ControllerBase
{
    /// <remarks>
    /// Yinelenebilir, kimse aynı haberi ikinci kez almaz. <c>completed: false</c> ise yeniden gönderilir.
    /// </remarks>
    [HttpPost("belge-sureleri")]
    [ProducesResponseType<SendExpiryRemindersResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<SendExpiryRemindersResult> SendExpiryReminders(CancellationToken cancellationToken) =>
        sender.Send(new SendExpiryRemindersCommand(), cancellationToken);
}
