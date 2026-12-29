using System.ComponentModel.DataAnnotations;
using Ekipzen.Api.Hosting;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Occupations;
using Ekipzen.Domain.Common;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>Adresteki firmanın personeli. Firma yetkilisi de müşavir de ekler ve düzeltir; silme yoktur.</summary>
[ApiController]
[Route(TenantRoute.Prefix + "/personel")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class EmployeesController(ISender sender) : ControllerBase
{
    /// <summary>Sayfalı liste ve arama.</summary>
    /// <remarks>GET değildir: adres, barındırıcının erişim günlüğüne yazılır; aranan ad ya da TC oraya düşmemeli.</remarks>
    [HttpPost("ara")]
    [ProducesResponseType<PagedResult<EmployeeListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<EmployeeListItemDto>> Search(
        SearchEmployeesQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);

    /// <summary>Kartın resmî listelerden seçilen kodları: ayrılış nedenleri ve teşviklerin kanun numaraları.</summary>
    [HttpGet("kodlar")]
    [ProducesResponseType<EmployeeCodesDto>(StatusCodes.Status200OK)]
    public EmployeeCodesDto Codes() => new(TerminationReasons.All, InsuranceIncentives.All);

    /// <summary>SGK meslek kodlarında arama. Boş aramada listenin başı döner.</summary>
    /// <param name="ara">Meslek adından kelimeler ya da kod.</param>
    [HttpGet("meslekler")]
    [ProducesResponseType<OccupationMatches>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public OccupationMatches Occupations([MaxLength(100)] string? ara, [FromServices] OccupationList list) => list.Search(ara);

    [HttpGet("{personelId:int}")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    public Task<EmployeeDto> Get(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new GetEmployeeQuery(personelId), cancellationToken);

    /// <summary>Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir; ikinci bir personel açılmaz.</summary>
    [HttpPost]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeDto> Create(CreateEmployeeCommand command, CancellationToken cancellationToken) =>
        sender.Send(command, cancellationToken);

    [HttpPut("{personelId:int}")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeDto> Update(
        int personelId, UpdateEmployeeRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new UpdateEmployeeCommand(personelId, request.Version, request.Employee, request.DatesWereWrong),
            cancellationToken);

    /// <summary>
    /// İşten ayrılmış kişi geri döndü: biten dönem kartta saklanır, gönderilen kart yeni dönemi anlatır.
    /// Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir.
    /// </summary>
    [HttpPost("{personelId:int}/yeniden-ise-al")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeDto> Rehire(
        int personelId, RehireEmployeeRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new RehireEmployeeCommand(personelId, request.RequestId, request.Version, request.Employee),
            cancellationToken);

    /// <summary>Biten dönemin ayrılış nedenini yazar ya da düzeltir. Dönemin tarihleri ve iş bilgileri değişmez.</summary>
    [HttpPut("{personelId:int}/onceki-donemler/{donemId:int}/ayrilis-nedeni")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeDto> CorrectPastReason(
        int personelId, int donemId, CorrectPastReasonRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new CorrectPastReasonCommand(personelId, donemId, request.Version, request.TerminationReason), cancellationToken);
}

/// <param name="TerminationReasons">SGK'nın ayrılış nedenleri.</param>
/// <param name="Incentives">Sigorta primi teşvikleri; ilki "teşvik yok".</param>
public sealed record EmployeeCodesDto(IReadOnlyList<NamedCode> TerminationReasons, IReadOnlyList<NamedCode> Incentives);

/// <param name="Version">Kart okunurken gelen değer.</param>
/// <param name="DatesWereWrong">Düzeltme biten çalışma dönemini siliyorsa kişinin ayrıca verdiği onay.</param>
public sealed record UpdateEmployeeRequest(byte[] Version, EmployeeCard Employee, bool DatesWereWrong = false);

/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
/// <param name="Version">Kart okunurken gelen değer.</param>
/// <param name="Employee">Kişinin kartı; iş bilgileri yeni dönemindir.</param>
public sealed record RehireEmployeeRequest(Guid RequestId, byte[] Version, EmployeeCard Employee);

/// <param name="Version">Kart okunurken gelen değer.</param>
/// <param name="TerminationReason">SGK'nın kodu; boşsa neden silinir.</param>
public sealed record CorrectPastReasonRequest(byte[] Version, string? TerminationReason)
{
    /// <summary>Ayrılış nedeni günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(CorrectPastReasonRequest);
}
