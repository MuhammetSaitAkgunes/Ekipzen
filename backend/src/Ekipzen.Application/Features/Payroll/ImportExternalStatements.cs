using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Timesheets;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Payroll;

/// <summary>Kapanmış ayın kişileriyle dolu, tutarları boş Excel şablonu.</summary>
public sealed record GetExternalTemplateQuery(DateOnly Month) : IRequest<byte[]>;

/// <summary>Doldurulmuş şablonu ya da müşavirin kendi dosyasını okur. Dosya saklanmaz.</summary>
public sealed record ImportExternalStatementsCommand(DateOnly Month, byte[] Content) : IRequest<ExternalImportReport>
{
    public override string ToString() => nameof(ImportExternalStatementsCommand);
}

/// <param name="Saved">Yazılan kişi sayısı.</param>
/// <param name="Problems">Yazılmayan satırlar.</param>
/// <param name="Warnings">Yazılan ama bakılması gereken satırlar.</param>
public sealed record ExternalImportReport(
    int Saved, IReadOnlyList<ExternalRowProblem> Problems, IReadOnlyList<ExternalRowProblem> Warnings);

public sealed record ExternalRowProblem(int Row, string Message);

public interface IExternalTemplateWriter
{
    byte[] Write(IReadOnlyList<TemplatePerson> people);
}

public sealed class GetExternalTemplateQueryValidator : AbstractValidator<GetExternalTemplateQuery>
{
    public GetExternalTemplateQueryValidator() => RuleFor(x => x.Month).MustBeTimesheetMonth();
}

public sealed class ImportExternalStatementsCommandValidator : AbstractValidator<ImportExternalStatementsCommand>
{
    public ImportExternalStatementsCommandValidator()
    {
        RuleFor(x => x.Month).MustBeTimesheetMonth();
        RuleFor(x => x.Content).MustBeImportable();
    }
}

public sealed class ExternalStatementFileHandler(ISpreadsheetReader reader, IExternalTemplateWriter writer, IMonthlyPayStore records) :
    IRequestHandler<GetExternalTemplateQuery, byte[]>,
    IRequestHandler<ImportExternalStatementsCommand, ExternalImportReport>
{
    public async Task<byte[]> Handle(GetExternalTemplateQuery request, CancellationToken cancellationToken) =>
        writer.Write(await records.ListPeopleAsync(TimesheetMonth.Of(request.Month), cancellationToken));

    public async Task<ExternalImportReport> Handle(ImportExternalStatementsCommand request, CancellationToken cancellationToken)
    {
        var rows = ReadRows(request.Content, cancellationToken);
        var readable = rows.Where(row => row.Problem is null).ToList();
        var outcomes = await records.ImportExternalAsync(
            TimesheetMonth.Of(request.Month), readable.ConvertAll(row => row.Row), cancellationToken);
        return new ExternalImportReport(
            outcomes.Count(outcome => outcome.Problem is null),
            ToList(rows.Select(row => (row.Number, row.Problem))
                .Concat(readable.Zip(outcomes, (row, outcome) => (row.Number, outcome.Problem)))),
            ToList(readable.Zip(outcomes, (row, outcome) => (row.Number, outcome.Warning))));
    }

    private static List<ExternalRowProblem> ToList(IEnumerable<(int Number, string? Message)> rows) =>
        [.. from row in rows where row.Message is not null orderby row.Number select new ExternalRowProblem(row.Number, row.Message)];

    private IReadOnlyList<ParsedExternalRow> ReadRows(byte[] content, CancellationToken cancellationToken)
    {
        var sheet = reader.Read(content, ImportLimits.HeaderSearch + ImportLimits.Rows, cancellationToken: cancellationToken)
            .FirstOrDefault(s => s.Rows.Count > 0) ?? throw ImportFileRules.Rejected("Dosyada dolu bir sayfa bulunamadı.");
        var rows = ExternalStatementSheet.Read(sheet);
        return (sheet.HasMore, rows.Count) switch
        {
            (true, _) => throw ImportFileRules.Rejected($"Bir seferde en çok {ImportLimits.Rows} satır okunabilir. Dosyayı bölün."),
            (_, 0) => throw ImportFileRules.Rejected("Dosyada tutarı yazılmış bir satır yok."),
            _ => rows,
        };
    }
}
