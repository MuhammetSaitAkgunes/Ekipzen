using Ekipzen.Application.Features.Payroll;
using Ekipzen.Infrastructure.Spreadsheets;

namespace Ekipzen.Infrastructure.Payroll;

/// <summary>Kişiler dolu, tutarlar boş. TC yazılmaz: dosya e-postayla dolaşabilir, personel no yeter.</summary>
public sealed class ExternalTemplateWriter : IExternalTemplateWriter
{
    private const int NameWidth = 28;
    private const int AmountWidth = 18;

    public byte[] Write(DateOnly month, IReadOnlyList<TemplatePerson> people)
    {
        IReadOnlyList<OutputCell> header =
        [
            OutputCell.RequiredHeader(ExternalStatementSheet.EmployeeNumber), OutputCell.Header(ExternalStatementSheet.FullName),
            .. ExternalStatementSheet.LineHeaders.Select(OutputCell.Header),
        ];
        var rows = people.Select(IReadOnlyList<OutputCell> (person) =>
        [
            OutputCell.Of(person.EmployeeId), OutputCell.Of($"{person.FirstName} {person.LastName}"),
            .. ExternalStatementSheet.LineHeaders.Select(_ => OutputCell.Amount(null)),
        ]);
        return XlsxWriter.Write(new OutputSheet($"Bordro {StatedMonths.Name(month)}", [header, .. rows])
        {
            ColumnWidths = [AmountWidth, NameWidth, .. ExternalStatementSheet.LineHeaders.Select(_ => AmountWidth)],
            FrozenRows = 1,
        });
    }
}
