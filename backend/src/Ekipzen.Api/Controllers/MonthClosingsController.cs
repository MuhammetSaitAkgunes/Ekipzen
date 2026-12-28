using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Closing;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Ay kapanışı. Listeyi firma yetkilisi de müşavir de görür; ayı yalnız firma yetkilisi kapatır, gerekçeyle ikisi de açar.
/// </summary>
/// <remarks>Adresteki ay, ilk günüyle yazılır: <c>2026-11-01</c>.</remarks>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class MonthClosingsController(ISender sender) : ControllerBase
{
    [HttpGet("ay-kapanislari")]
    [ProducesResponseType<IReadOnlyList<MonthStateDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<MonthStateDto>> OfYear(int year, CancellationToken cancellationToken) =>
        sender.Send(new ListMonthStatesQuery(year), cancellationToken);

    /// <summary>Ayın durumu, kontrol listesi ve geçmişi.</summary>
    [HttpGet("ay-kapanislari/{ay}")]
    [ProducesResponseType<MonthClosingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<MonthClosingDto> OfMonth(DateOnly ay, CancellationToken cancellationToken) =>
        sender.Send(new GetMonthClosingQuery(ay), cancellationToken);

    [HttpPost("ay-kapanislari/{ay}/kapat")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Close(DateOnly ay, CloseMonthRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new CloseMonthCommand(ay, request.RequestId, request.Fingerprint), cancellationToken);
        return NoContent();
    }

    [HttpPost("ay-kapanislari/{ay}/geri-ac")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reopen(DateOnly ay, ReopenMonthRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new ReopenMonthCommand(ay, request.ClosingId, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Kişinin çalıştığı ama kapanıştan sonra eklendiği için donmuş kaydında olmadığı kapalı aylar.</summary>
    [HttpGet("personel/{personelId:int}/disinda-kaldigi-aylar")]
    [ProducesResponseType<IReadOnlyList<DateOnly>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<DateOnly>> LeftOut(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new ListLeftOutMonthsQuery(personelId), cancellationToken);
}

/// <param name="RequestId">Onayla birlikte üretilir, yeniden göndermede değişmez.</param>
/// <param name="Fingerprint">Onaylanan kontrol listesiyle gelen değer.</param>
public sealed record CloseMonthRequest(Guid RequestId, string Fingerprint)
{
    /// <summary>Çerçeve eylemin girdilerini ayrıntılı günlüğe yazar; özet ücretlerden de hesaplanır.</summary>
    public override string ToString() => nameof(CloseMonthRequest);
}

/// <param name="ClosingId">Ekranda görülen kapanış.</param>
/// <param name="Reason">Ayın neden geri açıldığı.</param>
public sealed record ReopenMonthRequest(int ClosingId, string? Reason)
{
    /// <summary>Çerçeve eylemin girdilerini ayrıntılı günlüğe yazar; gerekçede kişisel bilgi geçebilir.</summary>
    public override string ToString() => nameof(ReopenMonthRequest);
}
