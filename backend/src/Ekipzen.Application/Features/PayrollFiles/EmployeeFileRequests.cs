using Ekipzen.Application.Common;
using Ekipzen.Domain.PayrollFiles;
using Ekipzen.Domain.Timesheets;
using MediatR;

namespace Ekipzen.Application.Features.PayrollFiles;

/// <summary>Personel dosyasına kimler girebilir ve kimde ne eksik? Dosya üretmez, kayıt yazmaz.</summary>
public sealed record PreviewEmployeeFileQuery(string Format, int Year, int Month)
    : IRequest<IReadOnlyList<PayrollFilePersonDto>>, IPayrollFileRequest;

/// <param name="People">Dosyaya girecek satırlar. Zorunlu alanı boş olan kişi varsa dosya hiç üretilmez.</param>
public sealed record DownloadEmployeeFileCommand(string Format, int Year, int Month, IReadOnlyList<EmploymentKey> People)
    : IRequest<PayrollFile>, IPayrollFileDownload;

public sealed class PreviewEmployeeFileQueryValidator : PayrollFileRequestValidator<PreviewEmployeeFileQuery>;

public sealed class DownloadEmployeeFileCommandValidator : PayrollFileDownloadValidator<DownloadEmployeeFileCommand>;

public sealed class EmployeeFileHandler(
    PayrollFileFormats formats, IPayrollFileReader reader, IPayrollFileLog log, ICurrentAccess access) :
    IRequestHandler<PreviewEmployeeFileQuery, IReadOnlyList<PayrollFilePersonDto>>,
    IRequestHandler<DownloadEmployeeFileCommand, PayrollFile>
{
    public async Task<IReadOnlyList<PayrollFilePersonDto>> Handle(
        PreviewEmployeeFileQuery request, CancellationToken cancellationToken)
    {
        var format = formats.Get(request.Format);
        var month = new TimesheetMonth(request.Year, request.Month);
        return [.. (await reader.EmployeesOfAsync(month, cancellationToken))
            .Select(row => row.ToDto(preselected: TimesheetMonth.Of(row.Card.HireDate!.Value) == month, format.Check(row)))];
    }

    public async Task<PayrollFile> Handle(DownloadEmployeeFileCommand request, CancellationToken cancellationToken)
    {
        var format = formats.Get(request.Format);
        var month = new TimesheetMonth(request.Year, request.Month);
        var rows = (await reader.EmployeesOfAsync(month, cancellationToken)).Pick(request.People, format.Check);
        var content = format.Write(new EmployeeFileData(access.CompanyName, month, rows));
        await log.RecordAsync(PayrollFileKind.Employees, format, month, rows.Count, cancellationToken);
        return PayrollFileFormats.Name(format, access.CompanyName, "personel", month, content);
    }
}
