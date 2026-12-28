using Ekipzen.Api.Hosting;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Firmanın ve kişinin hesap kuralları, personelin ücreti, sigorta ve vergi durumu, puantajın ek kazanç hesabı. İki rol de görür ve değiştirir.
/// </summary>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class PayController(ISender sender, TimeProvider clock) : ControllerBase
{
    private const string Rules = "hesap-kurallari";
    private const string RulesOfEmployee = "personel/{personelId:int}/hesap-kurallari";
    private const string Wages = "personel/{personelId:int}/ucretler";
    private const string PayrollStatuses = "personel/{personelId:int}/sigorta-durumu";

    /// <summary>Hesap kalemleri, ekrandaki sırasıyla; kanundaki değeri ve dayanağıyla.</summary>
    [HttpGet("hesap-kalemleri")]
    [ProducesResponseType<IReadOnlyList<PayItemDto>>(StatusCodes.Status200OK)]
    public IReadOnlyList<PayItemDto> Items()
    {
        var today = clock.TodayInTurkey();
        return
        [
            .. from item in PayItemCatalog.Items
               let law = item.LawOn(today)
               select new PayItemDto(
                   item.Item, item.Limit, law?.Value,
                   [.. (law?.Sources ?? []).Select(source => new PaySourceDto(source.Title, source.Url))]),
        ];
    }

    /// <summary>Bu ay geçerli değerler ve kurallar. Personelin adresinde yalnız kendi kuralları listelenir.</summary>
    [HttpGet(Rules)]
    [HttpGet(RulesOfEmployee)]
    [ProducesResponseType<PayRulesDto>(StatusCodes.Status200OK)]
    public Task<PayRulesDto> ReadRules([FromRoute] int? personelId, CancellationToken cancellationToken) =>
        sender.Send(new GetPayRulesQuery(personelId), cancellationToken);

    /// <summary>
    /// Adresteki günden geçerli kuralı yazar; o günde kural varsa düzeltir. Gün ayın ilk günüdür, kişide yeniden işe giriş günü de olabilir.
    /// </summary>
    [HttpPut(Rules + "/{gun}")]
    [HttpPut(RulesOfEmployee + "/{gun}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveRule(
        [FromRoute] int? personelId, DateOnly gun, SavePayRuleRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SavePayRuleCommand(personelId, gun, request.Version, request.Values), cancellationToken);
        return NoContent();
    }

    /// <summary>Yanlış ayla girilen kuralı siler.</summary>
    [HttpPost(Rules + "/{gun}/sil")]
    [HttpPost(RulesOfEmployee + "/{gun}/sil")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteRule(
        [FromRoute] int? personelId, DateOnly gun, DeletePayTermRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeletePayRuleCommand(personelId, gun, request.Version), cancellationToken);
        return NoContent();
    }

    /// <summary>Personelin ücretleri, en yenisi önce.</summary>
    [HttpGet(Wages)]
    [ProducesResponseType<WagesDto>(StatusCodes.Status200OK)]
    public Task<WagesDto> ListWages(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new ListWagesQuery(personelId), cancellationToken);

    /// <summary>Adresteki günden (ayın ilk günü ya da yeniden işe giriş günü) geçerli ücreti yazar; o günde ücret varsa düzeltir.</summary>
    [HttpPut(Wages + "/{gun}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveWage(
        int personelId, DateOnly gun, SaveWageRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SaveWageCommand(personelId, gun, request.Version, request.Amount, request.Basis), cancellationToken);
        return NoContent();
    }

    /// <summary>Yanlış ayla girilen ücreti siler.</summary>
    [HttpPost(Wages + "/{gun}/sil")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteWage(
        int personelId, DateOnly gun, DeletePayTermRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteWageCommand(personelId, gun, request.Version), cancellationToken);
        return NoContent();
    }

    /// <summary>Personelin aylara göre sigorta ve vergi durumu, en yenisi önce.</summary>
    [HttpGet(PayrollStatuses)]
    [ProducesResponseType<PayrollStatusesDto>(StatusCodes.Status200OK)]
    public Task<PayrollStatusesDto> ListPayrollStatuses(int personelId, CancellationToken cancellationToken) =>
        sender.Send(new ListPayrollStatusesQuery(personelId), cancellationToken);

    /// <summary>Adresteki günden (ayın ilk günü ya da yeniden işe giriş günü) geçerli durumu yazar; o günde kayıt varsa düzeltir.</summary>
    [HttpPut(PayrollStatuses + "/{gun}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SavePayrollStatus(
        int personelId, DateOnly gun, SavePayrollStatusRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SavePayrollStatusCommand(personelId, gun, request.Version, request.Values), cancellationToken);
        return NoContent();
    }

    /// <summary>Yanlış günle girilen durumu siler.</summary>
    [HttpPost(PayrollStatuses + "/{gun}/sil")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeletePayrollStatus(
        int personelId, DateOnly gun, DeletePayTermRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeletePayrollStatusCommand(personelId, gun, request.Version), cancellationToken);
        return NoContent();
    }

    /// <summary>Puantajdaki çalışmanın aylık ücrete eklediği kazançlar. Bordro değildir, vergi ve kesinti içermez.</summary>
    [HttpGet("personel/{personelId:int}/puantaj/hesap")]
    [ProducesResponseType<EmployeePayDto>(StatusCodes.Status200OK)]
    public Task<EmployeePayDto> OfEmployee(int personelId, int year, int month, CancellationToken cancellationToken) =>
        sender.Send(new GetEmployeePayQuery(personelId, year, month), cancellationToken);
}

/// <param name="Version">Düzeltirken, kural okunurken gelen değer; yeni kuralda boş.</param>
/// <param name="Values">Yalnız farklı olan kalemler.</param>
public sealed record SavePayRuleRequest(byte[]? Version, IReadOnlyList<PayRuleValue> Values);

/// <param name="Version">Düzeltirken, ücret okunurken gelen değer; yeni ücrette boş.</param>
/// <param name="Amount">Tam ayın ücreti.</param>
/// <param name="Basis">Net ya da brüt.</param>
public sealed record SaveWageRequest(byte[]? Version, decimal? Amount, WageBasis? Basis)
{
    public override string ToString() => nameof(SaveWageRequest);
}

/// <param name="Version">Düzeltirken, kayıt okunurken gelen değer; yeni kayıtta boş.</param>
/// <param name="Values">O günden geçerli durum.</param>
public sealed record SavePayrollStatusRequest(byte[]? Version, PayrollStatusValues Values);

/// <param name="Version">Kayıt okunurken gelen değer.</param>
public sealed record DeletePayTermRequest(byte[] Version);
