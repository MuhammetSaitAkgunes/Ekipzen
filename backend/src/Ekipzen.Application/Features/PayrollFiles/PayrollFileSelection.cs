using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using FluentValidation;

namespace Ekipzen.Application.Features.PayrollFiles;

public interface IPayrollFileRequest
{
    int Year { get; }

    int Month { get; }
}

/// <summary>Dosya indirme isteği: hangi kişilerin satırları gireceğini söyler.</summary>
public interface IPayrollFileDownload : IPayrollFileRequest
{
    IReadOnlyList<EmploymentKey> People { get; }
}

public abstract class PayrollFileRequestValidator<T> : AbstractValidator<T>
    where T : IPayrollFileRequest
{
    protected PayrollFileRequestValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(HolidayCalendar.FirstYear, HolidayCalendar.LastYear).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
    }
}

public abstract class PayrollFileDownloadValidator<T> : PayrollFileRequestValidator<T>
    where T : IPayrollFileDownload
{
    private const int MaxPeople = 5000;

    protected PayrollFileDownloadValidator() => RuleFor(x => x.People)
        .NotEmpty().WithMessage("Dosyaya girecek en az bir kişi seçilmeli.")
        .Must(people => people is null || people.Count <= MaxPeople).WithMessage($"Bir dosyaya en çok {MaxPeople} kişi girer.");
}

/// <summary>İki dosyanın ortak kuralı: kim girebilir, seçilenler hâlâ girebiliyor mu?</summary>
internal static class PayrollFileSelection
{
    /// <exception cref="ConflictException">Seçilen bir satır artık yok ya da zorunlu bir alanı boş.</exception>
    public static List<T> Pick<T>(this IReadOnlyList<T> rows, IReadOnlyList<EmploymentKey> people, Func<T, FileRowCheck> check)
        where T : IPayrollFileRow
    {
        var wanted = people.ToHashSet();
        var picked = rows.Where(row => wanted.Contains(new EmploymentKey(row.EmployeeId, row.Card.HireDate!.Value))).ToList();
        return picked.Count == wanted.Count && picked.TrueForAll(row => check(row).Missing.Count == 0)
            ? picked
            : throw new ConflictException(
                "Seçtiğiniz kişilerden birinin bilgisi bu arada değişti. Listeyi yenileyip eksiklere yeniden bakın.",
                ErrorCodes.RecordChanged);
    }

    public static PayrollFilePersonDto ToDto(this IPayrollFileRow row, bool preselected, FileRowCheck check) => new(
        row.EmployeeId, row.Card.FirstName!, row.Card.LastName!, row.Card.HireDate!.Value, row.Card.TerminationDate, preselected,
        check.Missing, check.Notes);
}
