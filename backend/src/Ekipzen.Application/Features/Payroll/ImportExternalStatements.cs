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
/// <param name="TaxBases">Dosyada önceki ayların vergi matrahı da bulunan kişiler, dosyadaki sırayla. Söylenecek bir şeyi olmayan yazılmaz.</param>
/// <param name="MonthStated">Dosyada ay yazıyor ve ekrandakiyle aynı. Yazmıyorsa başka ayın dosyası ayırt edilemez.</param>
public sealed record ExternalImportReport(
    int Saved, IReadOnlyList<ExternalRowProblem> Problems, IReadOnlyList<ExternalRowProblem> Warnings,
    IReadOnlyList<ImportedTaxBase> TaxBases, bool MonthStated);

public sealed record ExternalRowProblem(int Row, string Message);

public interface IExternalTemplateWriter
{
    byte[] Write(DateOnly month, IReadOnlyList<TemplatePerson> people);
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

public sealed class ExternalStatementFileHandler(ExternalStatementFile file, IExternalTemplateWriter writer, IMonthlyPayStore records) :
    IRequestHandler<GetExternalTemplateQuery, byte[]>,
    IRequestHandler<ImportExternalStatementsCommand, ExternalImportReport>
{
    public async Task<byte[]> Handle(GetExternalTemplateQuery request, CancellationToken cancellationToken) =>
        writer.Write(
            TimesheetMonth.Of(request.Month).First, await records.ListPeopleAsync(TimesheetMonth.Of(request.Month), cancellationToken));

    public async Task<ExternalImportReport> Handle(ImportExternalStatementsCommand request, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(request.Month);
        var sheet = file.Read(request.Content, month.First, cancellationToken);
        var outcomes = await records.ImportExternalAsync(month, [.. sheet.Rows.Select(row => row.Row)], cancellationToken);
        var results = sheet.Rows.Zip(outcomes).ToList();
        return new ExternalImportReport(
            outcomes.Count(outcome => outcome.Problem is null),
            ToList(results.Select(r => (r.First.Number, r.Second.Problem))),
            ToList(results.Where(r => r.Second.Problem is null)
                .SelectMany(r => r.Second.Warnings.Append(r.First.Remark).Select(message => (r.First.Number, message)))),
            [.. outcomes.Select(outcome => outcome.TaxBase).OfType<ImportedTaxBase>()],
            sheet.Months.Count > 0);
    }

    private static List<ExternalRowProblem> ToList(IEnumerable<(int Number, string? Message)> rows) =>
        [.. from row in rows where row.Message is not null orderby row.Number select new ExternalRowProblem(row.Number, row.Message)];
}
