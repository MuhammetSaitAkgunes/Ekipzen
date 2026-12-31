using Ekipzen.Application.Features.Personnel.Occupations;
using Ekipzen.Domain.Common;
using Ekipzen.Domain.Payroll;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Kaydedilse ne olacağını satır satır gösterir, hiçbir şey yazmaz.</summary>
public sealed record PreviewEmployeeImportQuery(ImportSelection Selection) : IRequest<EmployeeImportReport>;

/// <summary>Sağlam satırları ekler, kayıtlı kişilerin boş bilgilerini doldurur; hatalı olanları atlar.</summary>
/// <param name="RequestId">Önizlemeyle birlikte üretilir. Yanıtı ulaşmayan aktarım aynı numarayla güvenle yinelenir.</param>
public sealed record ImportEmployeesCommand(Guid RequestId, ImportSelection Selection) : IRequest<EmployeeImportReport>;

/// <param name="Rows">Dosyadaki sırayla.</param>
public sealed record EmployeeImportReport(IReadOnlyList<ImportRowDto> Rows);

/// <summary>TC'nin kendisi yoktur, yalnız okunup okunmadığı görünür.</summary>
/// <param name="Row">Excel'deki satır numarası.</param>
/// <param name="IsHidden">Satır Excel'de gizli ya da süzülmüş; yine de aktarılır, kişi önizlemede görür.</param>
/// <param name="Occupation">Kodu okunan meslek, resmî listedeki adıyla.</param>
/// <param name="Written">Yazılan ya da yazılacak alanlar.</param>
/// <param name="Differences">Kayıtlıdan farklı olduğu için alınmayan alanlar.</param>
/// <param name="Notices">Satırın kaydedilmesini engellemeyen uyarılar.</param>
public sealed record ImportRowDto(
    int Row,
    bool IsHidden,
    ImportRowStatus Status,
    string? FirstName,
    string? LastName,
    DateOnly? BirthDate,
    DateOnly? HireDate,
    string? JobTitle,
    bool HasNationalId,
    int? EmployeeId,
    string? Note,
    IReadOnlyList<ImportIssue> Issues,
    NamedCode? Occupation,
    IReadOnlyList<ImportField> Written,
    IReadOnlyList<ImportField> Differences,
    ImportWageDto? Wage,
    IReadOnlyList<ImportIssue> Notices)
{
    public override string ToString() => $"{nameof(ImportRowDto)} {Row}";
}

/// <param name="EffectiveFrom">Geçerli olduğu ilk gün.</param>
public sealed record ImportWageDto(DateOnly EffectiveFrom, decimal Amount, WageBasis Basis)
{
    public override string ToString() => nameof(ImportWageDto);
}

public sealed class PreviewEmployeeImportQueryValidator : AbstractValidator<PreviewEmployeeImportQuery>
{
    public PreviewEmployeeImportQueryValidator(IValidator<ImportSelection> selection) =>
        RuleFor(x => x.Selection).NotNull().SetValidator(selection);
}

public sealed class ImportEmployeesCommandValidator : AbstractValidator<ImportEmployeesCommand>
{
    public ImportEmployeesCommandValidator(IValidator<ImportSelection> selection)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Selection).NotNull().SetValidator(selection);
        RuleFor(x => x.Selection.Choices.WageFrom)
            .NotNull().When(x => x.Selection?.Columns.Values.Any(field => field is ImportField.Wage or ImportField.IsMinimumWage) == true)
            .WithMessage("Dosyadaki ücretin geçerli olduğu ilk ay seçilmeli.");
    }
}

public sealed class EmployeeImportHandler(
    ISpreadsheetReader reader, IValidator<EmployeeCard> rules, OccupationList occupations, IEmployeeImportStore employees)
    : IRequestHandler<PreviewEmployeeImportQuery, EmployeeImportReport>,
        IRequestHandler<ImportEmployeesCommand, EmployeeImportReport>
{
    public Task<EmployeeImportReport> Handle(PreviewEmployeeImportQuery request, CancellationToken cancellationToken) =>
        RunAsync(request.Selection, Guid.Empty, employees.CheckAsync, cancellationToken);

    public Task<EmployeeImportReport> Handle(ImportEmployeesCommand request, CancellationToken cancellationToken) =>
        RunAsync(request.Selection, request.RequestId, employees.SaveAsync, cancellationToken);

    private async Task<EmployeeImportReport> RunAsync(
        ImportSelection selection,
        Guid requestId,
        Func<IReadOnlyList<ImportEntry>, CancellationToken, Task<IReadOnlyList<ImportOutcome>>> run,
        CancellationToken cancellationToken)
    {
        var rows = RepeatedRows.Mark(ReadRows(selection, cancellationToken));
        var rowId = selection.RowIds(requestId);
        var valid = rows.Where(row => row.Issues.Count == 0).ToList();
        var namesakes = RepeatedRows.Namesakes(rows);
        var outcomes = await run(
            valid.ConvertAll(row => new ImportEntry(rowId(row.Number), row.Card, row.Status)
            {
                Wage = row.Wage, HasNamesake = namesakes.Contains(PersonKey.Of(row.Card)!),
            }),
            cancellationToken);
        var byRow = valid.Zip(outcomes).ToDictionary(pair => pair.First.Number, pair => pair.Second);

        return new EmployeeImportReport(
            [.. rows.Select(row => ToDto(row, byRow.GetValueOrDefault(row.Number) ?? new(ImportRowStatus.Invalid)))]);
    }

    private List<ParsedRow> ReadRows(ImportSelection selection, CancellationToken cancellationToken)
    {
        var maxRows = ImportLimits.HeaderSearch + ImportLimits.Rows + 1;
        var sheet = reader.Read(selection.Content, maxRows, selection.Sheet, cancellationToken).SingleOrDefault() ?? throw ImportFileRules.Rejected("Seçilen sayfa dosyada bulunamadı.");
        var parser = new EmployeeRowParser(
            selection.Columns.ToDictionary(c => c.Value, c => c.Key), rules, occupations, selection.Choices);
        var rows = sheet.Rows.Where(row => row.Number > selection.HeaderRow && !parser.IsBlank(row)).ToList();

        if (rows.Count > ImportLimits.Rows || sheet.HasMore)
        {
            throw ImportFileRules.Rejected($"Bir seferde en çok {ImportLimits.Rows} satır aktarılabilir. Dosyayı bölün.");
        }

        return rows.Count > 0
            ? rows.ConvertAll(parser.Parse)
            : throw ImportFileRules.Rejected("Başlık satırının altında aktarılacak satır bulunamadı.");
    }

    private static ImportRowDto ToDto(ParsedRow row, ImportOutcome outcome) => new(
        row.Number,
        row.IsHidden,
        outcome.Status,
        row.Card.FirstName,
        row.Card.LastName,
        row.Card.BirthDate,
        row.Card.HireDate,
        row.Card.JobTitle,
        row.Card.NationalId is not null,
        outcome.EmployeeId,
        outcome.Note,
        row.Issues,
        row.Occupation,
        outcome.Written,
        outcome.Differences,
        outcome.Wage is { } wage ? new ImportWageDto(wage.EffectiveFrom, wage.Terms.Amount, wage.Terms.Basis) : null,
        [.. row.Notices, .. outcome.Notices]);
}
