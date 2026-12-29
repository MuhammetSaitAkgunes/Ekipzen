using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Reminders;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Müşavir paneli, firmaya elle hatırlatma ve kendiliğinden gidenlerin seçimi. WhatsApp'ta Gönder'e her zaman müşavirin kendisi
/// basar.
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

    /// <summary>
    /// Müşavirin kendiliğinden giden hatırlatmalardan kapattıkları, firmaları ve son hatırlatmalar. Müşavir olmayanda firma listesi
    /// boştur.
    /// </summary>
    [HttpGet("api/hatirlatmalar")]
    [ProducesResponseType<ReminderSettingsDto>(StatusCodes.Status200OK)]
    public Task<ReminderSettingsDto> Settings(CancellationToken cancellationToken) =>
        sender.Send(new GetReminderSettingsQuery(), cancellationToken);

    /// <summary>Bir hatırlatma türünü müşavirin bütün firmalarında açar ya da kapatır.</summary>
    [HttpPut("api/hatirlatmalar/secim")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Choose(SetReminderCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Bir hatırlatma türünü yalnız bu firmada açar ya da kapatır.</summary>
    [HttpPut(TenantRoute.Prefix + "/hatirlatma/secim")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ChooseForCompany(SetCompanyReminderCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Firmaya gidecek hatırlatma, alıcıları ve son hatırlatma. Yalnız müşavir.</summary>
    [HttpGet(TenantRoute.Prefix + "/hatirlatma")]
    [ProducesResponseType<ReminderPreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public Task<ReminderPreviewDto> Preview(CancellationToken cancellationToken) =>
        sender.Send(new GetReminderPreviewQuery(), cancellationToken);

    /// <summary>
    /// Yalnız istenen yoldan hatırlatır: e-postayı yollar ya da WhatsApp bağlantısını döner. Gitmeyen e-posta hata değildir, yanıtta
    /// yazar.
    /// </summary>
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
