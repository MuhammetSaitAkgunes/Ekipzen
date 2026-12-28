using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Timesheets;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// İstisnayla puantaj. Firma yetkilisi de müşavir de görür ve girer; silme yoktur, yanlış kayıt geri alınır.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class TimesheetsController(ISender sender) : ControllerBase
{
    /// <summary>Firmanın bir ayı: o ay çalışan herkesin günleri, toplamları ve belirsiz kalanları.</summary>
    [HttpGet("puantaj")]
    [ProducesResponseType<CompanyTimesheetDto>(StatusCodes.Status200OK)]
    public Task<CompanyTimesheetDto> OfCompany(
        [FromQuery] GetCompanyTimesheetQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);

    [HttpGet("personel/{personelId:int}/puantaj")]
    [ProducesResponseType<EmployeeTimesheetDto>(StatusCodes.Status200OK)]
    public Task<EmployeeTimesheetDto> OfEmployee(int personelId, int year, int month, CancellationToken cancellationToken) =>
        sender.Send(new GetEmployeeTimesheetQuery(personelId, year, month), cancellationToken);

    /// <summary>Eksik gün, çalışma ya da yemek günü yazar. Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir.</summary>
    [HttpPost("personel/{personelId:int}/puantaj-kayitlari")]
    [ProducesResponseType<TimesheetEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<TimesheetEntryDto> Add(
        int personelId, AddTimesheetEntryRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new AddTimesheetEntryCommand(personelId, request.RequestId, request.Entry, request.Replaced), cancellationToken);

    [HttpPost("personel/{personelId:int}/puantaj-kayitlari/{kayitId:int}/geri-al")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Withdraw(
        int personelId, int kayitId, WithdrawTimesheetEntryRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new WithdrawTimesheetEntryCommand(personelId, kayitId, request.Version), cancellationToken);
        return NoContent();
    }

    /// <summary>İstirahat raporunu onaylı izin olarak yazar; geri almak izni iptal etmektir.</summary>
    [HttpPost("personel/{personelId:int}/raporlar")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<LeaveRequestDto> AddSickReport(
        int personelId, AddSickReportRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new AddSickReportCommand(personelId, request.RequestId, request.StartDate, request.EndDate), cancellationToken);

    /// <summary>Eksik gün kaydında seçilebilen nedenler, ekrandaki sırasıyla.</summary>
    [HttpGet("eksik-gun-nedenleri")]
    [ProducesResponseType<IReadOnlyList<MissingReason>>(StatusCodes.Status200OK)]
    public IReadOnlyList<MissingReason> Reasons() => MissingReasonCatalog.Enterable;
}

/// <param name="RequestId">Formla birlikte üretilir, yeniden göndermede değişmez.</param>
/// <param name="Entry">Kaydın alanları.</param>
/// <param name="Replaced">Düzeltmeyse, yerine geçilen kayıt.</param>
public sealed record AddTimesheetEntryRequest(Guid RequestId, TimesheetEntryDetails Entry, ReplacedEntry? Replaced);

/// <param name="Version">Kayıt okunurken gelen değer.</param>
public sealed record WithdrawTimesheetEntryRequest(byte[] Version);

/// <param name="RequestId">Formla birlikte üretilir, yeniden göndermede değişmez.</param>
/// <param name="StartDate">Raporun ilk günü.</param>
/// <param name="EndDate">Raporun son günü.</param>
public sealed record AddSickReportRequest(Guid RequestId, DateOnly? StartDate, DateOnly? EndDate)
{
    /// <summary>Bir raporun varlığı da sağlık bilgisidir; çerçeve eylemin girdilerini ayrıntılı günlüğe yazar.</summary>
    public override string ToString() => nameof(AddSickReportRequest);
}
