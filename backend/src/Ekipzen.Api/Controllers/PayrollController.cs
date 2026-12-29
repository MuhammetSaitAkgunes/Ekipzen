using Ekipzen.Api.Hosting;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>
/// Kapanmış ayın bordrosu. Firma yetkilisi de müşavir de görür ve girdilerini yazar; yalnız müşavir onaylar. Resmi bordro
/// değildir, müşavirin kendi programındaki bordroyu denetler.
/// </summary>
/// <remarks>Adresteki ay, ilk günüyle yazılır: <c>2026-11-01</c>.</remarks>
[ApiController]
[Route(TenantRoute.Prefix)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status409Conflict)]
[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
public sealed class PayrollController(ISender sender) : ControllerBase
{
    private const string WorkbookType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("bordro/{ay}")]
    [ProducesResponseType<PayrollMonthDto>(StatusCodes.Status200OK)]
    public Task<PayrollMonthDto> OfMonth(DateOnly ay, CancellationToken cancellationToken) =>
        sender.Send(new GetPayrollMonthQuery(ay), cancellationToken);

    /// <summary>Bir kişinin hesabı satır satır, girdileri ve karşılaştırması.</summary>
    [HttpGet("bordro/{ay}/personel/{personelId:int}")]
    [ProducesResponseType<PayrollPersonDetailDto>(StatusCodes.Status200OK)]
    public Task<PayrollPersonDetailDto> OfPerson(DateOnly ay, int personelId, CancellationToken cancellationToken) =>
        sender.Send(new GetPayrollPersonQuery(ay, personelId), cancellationToken);

    [HttpPut("bordro/{ay}/personel/{personelId:int}/girdiler")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveEntry(
        DateOnly ay, int personelId, MonthlyEntryRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SaveMonthlyEntryCommand(personelId, ay, request.Version, request.Values), cancellationToken);
        return NoContent();
    }

    /// <summary>Müşavirin programındaki tutarlar, elle.</summary>
    [HttpPut("bordro/{ay}/personel/{personelId:int}/dokum")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveExternal(
        DateOnly ay, int personelId, ExternalStatementRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SaveExternalStatementCommand(personelId, ay, request.Version, request.Amounts), cancellationToken);
        return NoContent();
    }

    /// <summary>Ayın kişileriyle dolu, tutarları boş Excel dosyası.</summary>
    [HttpGet("bordro/{ay}/dokum-sablonu")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Template(DateOnly ay, CancellationToken cancellationToken) => this.Attachment(new DocumentFile(
        await sender.Send(new GetExternalTemplateQuery(ay), cancellationToken), $"bordro-karsilastirma-{ay:yyyy-MM}.xlsx", WorkbookType));

    /// <summary>Doldurulmuş dosyayı okur; sağlam satırlar yazılır, yazılamayanlar gerekçesiyle döner. Dosya saklanmaz.</summary>
    [HttpPost("bordro/{ay}/dokum")]
    [RequestSizeLimit(ImportUpload.MaxRequestBytes)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = ImportUpload.MaxRequestBytes, MemoryBufferThreshold = ImportUpload.MaxRequestBytes)]
    [ProducesResponseType<ExternalImportReport>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ExternalImportReport> ImportExternal(DateOnly ay, IFormFile? file, CancellationToken cancellationToken) =>
        await sender.Send(
            new ImportExternalStatementsCommand(ay, await ImportUpload.ReadAsync(file, cancellationToken)), cancellationToken);

    [HttpPost("bordro/{ay}/onayla")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Approve(DateOnly ay, ApprovePayrollRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(
            new ApprovePayrollCommand(ay, request.RequestId, request.Fingerprint, request.AcceptsOpenItems), cancellationToken);
        return NoContent();
    }

    [HttpPost("bordro/{ay}/onayi-geri-al")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Withdraw(DateOnly ay, WithdrawPayrollRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new WithdrawPayrollCommand(ay, request.PayrollId, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Firmanın bordro ayarları, en yenisi önce.</summary>
    [HttpGet("bordro-ayarlari")]
    [ProducesResponseType<IReadOnlyList<PayrollSettingsDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PayrollSettingsDto>> Settings(CancellationToken cancellationToken) =>
        sender.Send(new ListPayrollSettingsQuery(), cancellationToken);

    /// <summary>Ayar, yazıldığı aydan yenisi yazılana kadar geçerlidir.</summary>
    [HttpPut("bordro-ayarlari/{ay}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveSettings(DateOnly ay, PayrollSettingsRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(
            new SavePayrollSettingsCommand(ay, request.Version, request.MealPayment, request.EmployerDiscount), cancellationToken);
        return NoContent();
    }

    [HttpPost("bordro-ayarlari/{ay}/sil")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteSettings(DateOnly ay, DeletePayTermRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeletePayrollSettingsCommand(ay, request.Version), cancellationToken);
        return NoContent();
    }
}

/// <param name="Version">Kayıt okunurken gelen değer; hiç yazılmamışsa boş.</param>
/// <param name="Values">Ayın girdileri.</param>
public sealed record MonthlyEntryRequest(byte[]? Version, MonthlyPayValues Values)
{
    /// <summary>Çerçeve eylemin girdilerini ayrıntılı günlüğe yazar; tutar düşmemeli.</summary>
    public override string ToString() => nameof(MonthlyEntryRequest);
}

/// <param name="Version">Kayıt okunurken gelen değer; hiç yazılmamışsa boş.</param>
/// <param name="Amounts">Yalnız bilinen kalemler; boş liste dökümü siler.</param>
public sealed record ExternalStatementRequest(byte[]? Version, IReadOnlyList<ExternalAmount> Amounts)
{
    public override string ToString() => nameof(ExternalStatementRequest);
}

/// <param name="RequestId">Onayla birlikte üretilir, yeniden göndermede değişmez.</param>
/// <param name="Fingerprint">Onaylanan bordroyla gelen değer.</param>
/// <param name="AcceptsOpenItems">Hesaplanamayan, karşılaştırılmamış ve farklı çıkan kişileri müşavir gördü.</param>
public sealed record ApprovePayrollRequest(Guid RequestId, string Fingerprint, bool AcceptsOpenItems)
{
    /// <summary>Özet ücretlerden türer, günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(ApprovePayrollRequest);
}

/// <param name="PayrollId">Ekranda görülen onay.</param>
/// <param name="Reason">Onayın neden geri alındığı.</param>
public sealed record WithdrawPayrollRequest(int PayrollId, string? Reason)
{
    public override string ToString() => nameof(WithdrawPayrollRequest);
}

public sealed record PayrollSettingsRequest(byte[]? Version, MealPayment? MealPayment, EmployerDiscount? EmployerDiscount);
