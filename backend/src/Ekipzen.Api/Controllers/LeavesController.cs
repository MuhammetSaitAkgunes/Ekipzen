using Ekipzen.Api.Hosting;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Leave;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// İzin talepleri, kararları ve bakiyeler. Firma yetkilisi de müşavir de görür, girer ve karar verir; silme
/// yoktur, izin iptal edilir.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class LeavesController(ISender sender) : ControllerBase
{
    /// <summary>Bütün personelin izinleri, en yeni tarihli önce.</summary>
    [HttpGet("izinler")]
    [ProducesResponseType<PagedResult<CompanyLeaveDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<CompanyLeaveDto>> List(
        [FromQuery] ListCompanyLeavesQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);

    /// <summary>Çalışan personelin yıllık izin bakiyeleri.</summary>
    [HttpGet("izin-bakiyeleri")]
    [ProducesResponseType<PagedResult<LeaveBalanceDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<LeaveBalanceDto>> Balances(
        [FromQuery] ListLeaveBalancesQuery query, CancellationToken cancellationToken) => sender.Send(query, cancellationToken);

    /// <summary>Bir personelin talepleri ve çalışma dönemlerine göre izin defteri.</summary>
    [HttpGet("personel/{personelId:int}/izinler")]
    [ProducesResponseType<EmployeeLeaveDto>(StatusCodes.Status200OK)]
    public Task<EmployeeLeaveDto> OfEmployee(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new GetEmployeeLeaveQuery(personelId), cancellationToken);

    /// <summary>Bekleyen talep açar. Yanıt ulaşmazsa aynı <c>requestId</c> ile yinelenir.</summary>
    [HttpPost("personel/{personelId:int}/izinler")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<LeaveRequestDto> Create(int personelId, CreateLeaveRequest request, CancellationToken cancellationToken) =>
        sender.Send(new CreateLeaveCommand(personelId, request.RequestId, request.Leave), cancellationToken);

    /// <summary>Talebi onaylar; yıllık izinde sayılan gün bakiyeden düşer.</summary>
    [HttpPost("personel/{personelId:int}/izinler/{izinId:int}/onay")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<LeaveRequestDto> Approve(
        int personelId, int izinId, ApproveLeaveRequest request, CancellationToken cancellationToken) =>
        sender.Send(new ApproveLeaveCommand(personelId, izinId, request.Version, request.AllowOverdraft), cancellationToken);

    [HttpPost("personel/{personelId:int}/izinler/{izinId:int}/ret")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<LeaveRequestDto> Reject(
        int personelId, int izinId, CloseLeaveRequest request, CancellationToken cancellationToken) =>
        CloseAsync(personelId, izinId, request, LeaveClosing.Reject, cancellationToken);

    /// <summary>Bekleyen talepten vazgeçer ya da onaylı izni iptal eder; düşülen gün geri döner.</summary>
    [HttpPost("personel/{personelId:int}/izinler/{izinId:int}/iptal")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<LeaveRequestDto> Cancel(
        int personelId, int izinId, CloseLeaveRequest request, CancellationToken cancellationToken) =>
        CloseAsync(personelId, izinId, request, LeaveClosing.Cancel, cancellationToken);

    /// <summary>Açılış bakiyesini ya da düzeltmeyi deftere yazar.</summary>
    [HttpPost("personel/{personelId:int}/izin-hareketleri")]
    [ProducesResponseType<EmployeeLeaveDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<EmployeeLeaveDto> Adjust(int personelId, AdjustLeaveRequest request, CancellationToken cancellationToken) =>
        sender.Send(new AdjustLeaveBalanceCommand(personelId, request.RequestId, request.Movement), cancellationToken);

    private Task<LeaveRequestDto> CloseAsync(
        int employeeId, int id, CloseLeaveRequest request, LeaveClosing closing, CancellationToken cancellationToken) =>
        sender.Send(
            new CloseLeaveCommand(employeeId, id, request.Version, closing) 
            {
                Reason = request.Reason, MessageToEmployee = request.MessageToEmployee,
            },
            cancellationToken);
}

/// <param name="RequestId">Formla birlikte üretilir, yeniden göndermede değişmez.</param>
/// <param name="Leave">Talebin alanları.</param>
public sealed record CreateLeaveRequest(Guid RequestId, LeaveDetails Leave);

/// <param name="Version">Talep okunurken gelen değer.</param>
/// <param name="AllowOverdraft">Kişi bakiyenin eksiye düşeceğini görüp kabul ettiyse <c>true</c>.</param>
public sealed record ApproveLeaveRequest(byte[] Version, bool AllowOverdraft = false);

/// <param name="Version">Talep okunurken gelen değer.</param>
/// <param name="Reason">İsteğe bağlı gerekçe; firmanın kendi notudur.</param>
/// <param name="MessageToEmployee">İsteğe bağlı; çalışan kendi girişinde okur.</param>
public sealed record CloseLeaveRequest(byte[] Version, string? Reason, string? MessageToEmployee = null)
{
    /// <summary>Gerekçe sağlık bilgisi taşıyabilir; çerçeve eylemin girdilerini ayrıntılı günlüğe yazar.</summary>
    public override string ToString() => nameof(CloseLeaveRequest);
}

/// <param name="RequestId">Formla birlikte üretilir, yeniden göndermede değişmez.</param>
/// <param name="Movement">Yazılacak satır.</param>
public sealed record AdjustLeaveRequest(Guid RequestId, LeaveAdjustment Movement);
