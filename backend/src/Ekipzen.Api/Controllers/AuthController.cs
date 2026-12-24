using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ekipzen.Api.Controllers;

/// <summary>Kayıt ucu bilerek yok: hesap yalnız davetle açılır.</summary>
[ApiController]
[Route("api/auth")]
[EnableRateLimiting(AuthRateLimit.Policy)]
public sealed class AuthController(ISender sender) : ControllerBase
{
    /// <remarks>
    /// İki adımlı girişi olan kişide kodsuz istek 401 ve <c>code: two_factor_required</c> döner; aynı
    /// istek kodla yinelenir.
    /// </remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<AuthResponse> Login(LoginCommand command, CancellationToken cancellationToken) =>
        sender.Send(command, cancellationToken);

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<AuthResponse> Refresh(RefreshCommand command, CancellationToken cancellationToken) =>
        sender.Send(command, cancellationToken);

    /// <remarks>Anonimdir: erişim token'ının süresi dolmuş olsa da çıkış yapılabilmeli.</remarks>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(LogoutCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    [HttpPost("accept-invite")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AcceptInvite(AcceptInviteCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <remarks>Hesap olsa da olmasa da aynı yanıt; bağlantı arka planda gider.</remarks>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    [HttpPost("change-password")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<AuthResponse> ChangePassword(ChangePasswordCommand command, CancellationToken cancellationToken) =>
        sender.Send(command, cancellationToken);

    /// <remarks>Yeni bir anahtar üretir; daha önce gösterilen kare kod geçersiz kalır.</remarks>
    [HttpPost("two-factor/setup")]
    [ProducesResponseType<TwoFactorSetup>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<TwoFactorSetup> SetUpTwoFactor(CancellationToken cancellationToken) =>
        sender.Send(new SetUpTwoFactorCommand(), cancellationToken);

    [HttpPost("two-factor/enable")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<AuthResponse> EnableTwoFactor(EnableTwoFactorCommand command, CancellationToken cancellationToken) =>
        sender.Send(command, cancellationToken);
}
