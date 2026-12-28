using System.ComponentModel.DataAnnotations;
using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>Firmanın ve personelin çalışma düzeni, resmî tatiller ve izin türleri. İki rol de görür, düzeni iki rol de değiştirir.</summary>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class WorkPatternsController(ISender sender) : ControllerBase
{
    private const string Company = "calisma-duzeni";
    private const string OfEmployee = "personel/{personelId:int}/calisma-duzeni";

    /// <summary>Bütün düzenler, en yenisi önce. Personelin adresinde yalnız kendi düzenleri; boşsa firmanınkiyle çalışır.</summary>
    [HttpGet(Company)]
    [HttpGet(OfEmployee)]
    [ProducesResponseType<IReadOnlyList<WorkPatternDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<WorkPatternDto>> List([FromRoute] int? personelId, CancellationToken cancellationToken) =>
        sender.Send(new ListWorkPatternsQuery(personelId), cancellationToken);

    /// <summary>Adresteki günden geçerli düzeni yazar; o günde düzen varsa düzeltir.</summary>
    [HttpPut(Company + "/{tarih}")]
    [HttpPut(OfEmployee + "/{tarih}")]
    [ProducesResponseType<WorkPatternDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<WorkPatternDto> Save(
        [FromRoute] int? personelId, DateOnly tarih, SaveWorkPatternRequest request, CancellationToken cancellationToken) =>
        sender.Send(new SaveWorkPatternCommand(personelId, tarih, request.Version, request.Days), cancellationToken);

    /// <summary>Yanlış tarihle girilen düzeni siler. Onaylanmış izinler değişmez.</summary>
    [HttpDelete(Company + "/{tarih}")]
    [HttpDelete(OfEmployee + "/{tarih}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete([FromRoute] int? personelId, DateOnly tarih, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteWorkPatternCommand(personelId, tarih), cancellationToken);
        return NoContent();
    }

    /// <summary>Bir yılın resmî tatilleri. Takvimde olmayan yılda boştur.</summary>
    [HttpGet("resmi-tatiller")]
    [ProducesResponseType<IReadOnlyList<PublicHoliday>>(StatusCodes.Status200OK)]
    public IReadOnlyList<PublicHoliday> Holidays([Range(2000, 2100)] int yil) => HolidayCalendar.OfYear(yil);

    /// <summary>İzin türleri, ekrandaki sırasıyla.</summary>
    [HttpGet("izin-turleri")]
    [ProducesResponseType<IReadOnlyList<LeaveTypeDto>>(StatusCodes.Status200OK)]
    public IReadOnlyList<LeaveTypeDto> Types() =>
        [.. LeaveCatalog.Types.Select(t => new LeaveTypeDto(t.Code, t.Name, t.Pay, t.IsAnnual))];
}

/// <param name="Version">Düzeltirken, düzen okunurken gelen değer; yeni düzende boş.</param>
/// <param name="Days">Haftanın yedi günü.</param>
public sealed record SaveWorkPatternRequest(byte[]? Version, IReadOnlyList<WorkDay> Days);

public sealed record LeaveTypeDto(string Code, string Name, LeavePay Pay, bool IsAnnual);
