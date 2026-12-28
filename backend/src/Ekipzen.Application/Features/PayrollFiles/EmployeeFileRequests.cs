using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.PayrollFiles;
using Ekipzen.Domain.Timesheets;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.PayrollFiles;

/// <summary>Personel dosyasına kimler girebilir ve kimde ne eksik? Dosya üretmez, kayıt yazmaz.</summary>
public sealed record PreviewEmployeeFileQuery(string Format, int Year, int Month) : IRequest<IReadOnlyList<EmployeeFilePersonDto>>;

/// <param name="People">Dosyaya girecek satırlar. Zorunlu alanı boş olan kişi varsa dosya hiç üretilmez.</param>
public sealed record DownloadEmployeeFileCommand(string Format, int Year, int Month, IReadOnlyList<EmploymentKey> People)
    : IRequest<PayrollFile>;

public sealed class PreviewEmployeeFileQueryValidator : AbstractValidator<PreviewEmployeeFileQuery>
{
    public PreviewEmployeeFileQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(HolidayCalendar.FirstYear, HolidayCalendar.LastYear).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
    }
}

public sealed class DownloadEmployeeFileCommandValidator : AbstractValidator<DownloadEmployeeFileCommand>
{
    private const int MaxPeople = 5000;

    public DownloadEmployeeFileCommandValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(HolidayCalendar.FirstYear, HolidayCalendar.LastYear).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
        RuleFor(x => x.People)
            .NotEmpty().WithMessage("Dosyaya girecek en az bir kişi seçilmeli.")
            .Must(people => people is null || people.Count <= MaxPeople).WithMessage($"Bir dosyaya en çok {MaxPeople} kişi girer.");
    }
}

public sealed class EmployeeFileHandler(
    PayrollFileFormats formats, IPayrollFileReader reader, IPayrollFileLog log, ICurrentAccess access) :
    IRequestHandler<PreviewEmployeeFileQuery, IReadOnlyList<EmployeeFilePersonDto>>,
    IRequestHandler<DownloadEmployeeFileCommand, PayrollFile>
{
    public async Task<IReadOnlyList<EmployeeFilePersonDto>> Handle(
        PreviewEmployeeFileQuery request, CancellationToken cancellationToken)
    {
        var format = formats.Get(request.Format);
        var month = new TimesheetMonth(request.Year, request.Month);
        return [.. (await reader.EmployeesOfAsync(month, cancellationToken)).Select(row => ToDto(row, month, format.Check(row)))];
    }

    public async Task<PayrollFile> Handle(DownloadEmployeeFileCommand request, CancellationToken cancellationToken)
    {
        var format = formats.Get(request.Format);
        var month = new TimesheetMonth(request.Year, request.Month);
        var wanted = request.People.ToHashSet();
        var rows = (await reader.EmployeesOfAsync(month, cancellationToken)).Where(row => wanted.Contains(KeyOf(row))).ToList();
        if (rows.Count < wanted.Count || rows.Exists(row => format.Check(row).Missing.Count > 0))
        {
            throw new ConflictException(
                "Seçtiğiniz kişilerden birinin bilgisi bu arada değişti. Listeyi yenileyip eksiklere yeniden bakın.",
                ErrorCodes.RecordChanged);
        }

        var content = format.Write(new EmployeeFileData(access.CompanyName, month, rows));
        await log.RecordAsync(PayrollFileKind.Employees, format, month, rows.Count, cancellationToken);
        return PayrollFileFormats.Name(format, access.CompanyName, "personel", month, content);
    }

    private static EmploymentKey KeyOf(EmployeeFileRow row) => new(row.EmployeeId, row.Card.HireDate!.Value);

    private static EmployeeFilePersonDto ToDto(EmployeeFileRow row, TimesheetMonth month, FileRowCheck check) => new(
        row.EmployeeId, row.Card.FirstName!, row.Card.LastName!, row.Card.HireDate!.Value, row.Card.TerminationDate,
        TimesheetMonth.Of(row.Card.HireDate.Value) == month, check.Missing, check.Notes);
}
