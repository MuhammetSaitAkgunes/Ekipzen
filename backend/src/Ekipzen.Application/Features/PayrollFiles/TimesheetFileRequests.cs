using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.PayrollFiles;
using Ekipzen.Domain.Timesheets;
using MediatR;

namespace Ekipzen.Application.Features.PayrollFiles;

/// <summary>Ay kapalı mı, puantaj dosyasına kimler girebilir ve kimde ne eksik? Dosya üretmez, kayıt yazmaz.</summary>
public sealed record PreviewTimesheetFileQuery(string Format, int Year, int Month) : IRequest<TimesheetFilePreviewDto>, IPayrollFileRequest;

/// <param name="ClosingId">Kişinin baktığı kapanış; ay arada açılıp yeniden kapatıldıysa dosya üretilmez.</param>
/// <param name="People">Dosyaya girecek satırlar.</param>
public sealed record DownloadTimesheetFileCommand(string Format, int Year, int Month, int ClosingId, IReadOnlyList<EmploymentKey> People)
    : IRequest<PayrollFile>, IPayrollFileDownload;

public sealed class PreviewTimesheetFileQueryValidator : PayrollFileRequestValidator<PreviewTimesheetFileQuery>;

public sealed class DownloadTimesheetFileCommandValidator : PayrollFileDownloadValidator<DownloadTimesheetFileCommand>;

public sealed class TimesheetFileHandler(
    PayrollFileFormats formats, IPayrollFileReader reader, IMonthClosingReader closings, IPayrollFileLog log, ICurrentAccess access) :
    IRequestHandler<PreviewTimesheetFileQuery, TimesheetFilePreviewDto>,
    IRequestHandler<DownloadTimesheetFileCommand, PayrollFile>
{
    public async Task<TimesheetFilePreviewDto> Handle(PreviewTimesheetFileQuery request, CancellationToken cancellationToken)
    {
        var format = formats.Get(request.Format);
        var month = new TimesheetMonth(request.Year, request.Month);
        if (await reader.FindClosedMonthAsync(month, cancellationToken) is not { } closed)
        {
            return new(null, null, 0, []);
        }

        var changes = (await closings.OfMonthAsync(month, cancellationToken)).LaterChanges;
        return new(
            closed.ClosingId, closed.ClosedAtUtc, changes.Count(c => c.Change == LaterChange.EmployeeAdded),
            [.. closed.Rows.Select(row => row.ToDto(preselected: true, format.Check(row)))]);
    }

    public async Task<PayrollFile> Handle(DownloadTimesheetFileCommand request, CancellationToken cancellationToken)
    {
        var format = formats.Get(request.Format);
        var month = new TimesheetMonth(request.Year, request.Month);
        var closed = await reader.FindClosedMonthAsync(month, cancellationToken) ?? throw new ConflictException(
            "Bu ay kapalı değil. Puantaj dosyası yalnız firmanın onaylayıp kapattığı aydan üretilir.", ErrorCodes.MonthNotClosed);
        if (closed.ClosingId != request.ClosingId)
        {
            throw new ConflictException(
                "Ay bu arada açılıp yeniden kapatıldı, sayıları değişmiş olabilir. Listeye yeniden bakın.", ErrorCodes.RecordChanged);
        }

        var rows = closed.Rows.Pick(request.People, format.Check);
        var content = format.Write(new TimesheetFileData(access.CompanyName, month, rows));
        await log.RecordAsync(PayrollFileKind.Timesheet, format, month, rows.Count, cancellationToken);
        return PayrollFileFormats.Name(format, access.CompanyName, "puantaj", month, content);
    }
}
