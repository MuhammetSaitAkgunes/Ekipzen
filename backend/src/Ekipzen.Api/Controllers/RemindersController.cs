using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Reminders;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Müşavir paneli ve firmaya hatırlatma. Kendiliğinden hatırlatma gitmez; e-postayı müşavirin isteği yollar, WhatsApp'ta Gönder'e
/// müşavirin kendisi basar.
/// </summary>
[ApiController]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class RemindersController(ISender sender) : ControllerBase
{
    /// <summary>Kişinin müşaviri olduğu firmalar ve neyi bekledikleri, acil olan önce. Okunamayan firmanın durumu boştur.</summary>
    [HttpGet("api/musavir-paneli")]
    [ProducesResponseType<IReadOnlyList<PanelCompanyDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PanelCompanyDto>> Panel(CancellationToken cancellationToken) =>
        sender.Send(new GetAdvisorPanelQuery(), cancellationToken);

    /// <summary>Firmaya gidecek hatırlatma, alıcıları ve son hatırlatma. Yalnız müşavir.</summary>
    [HttpGet(TenantRoute.Prefix + "/hatirlatma")]
    [ProducesResponseType<ReminderPreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public Task<ReminderPreviewDto> Preview(CancellationToken cancellationToken) =>
        sender.Send(new GetReminderPreviewQuery(), cancellationToken);

    /// <summary>E-postayı yollar, WhatsApp bağlantısını döner. Gitmeyen e-posta hata değildir, yanıtta yazar.</summary>
    [HttpPost(TenantRoute.Prefix + "/hatirlatma")]
    [ProducesResponseType<ReminderResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public Task<ReminderResultDto> Send(SendReminderCommand command, CancellationToken cancellationToken) =>
        sender.Send(command, cancellationToken);

    /// <summary>Hatırlatmaların gideceği WhatsApp numarası; boş gönderilirse silinir.</summary>
    [HttpPut(TenantRoute.Prefix + "/hatirlatma/whatsapp-numarasi")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SaveWhatsAppNumber(SaveWhatsAppNumberCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }
}
