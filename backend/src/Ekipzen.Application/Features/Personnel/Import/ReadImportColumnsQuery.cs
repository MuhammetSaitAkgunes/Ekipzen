using System.Text.RegularExpressions;
using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Dosyanın sütunları ve tahmin edilen karşılıkları.</summary>
/// <param name="Sheet">Boşsa başlıkları en çok tanınan sayfa seçilir.</param>
/// <param name="HeaderRow">Boşsa başlık satırı aranır.</param>
public sealed record ReadImportColumnsQuery(byte[] Content, string? Sheet, int? HeaderRow) : IRequest<ImportColumnsDto>;

/// <param name="Sheets">Görünen sayfaların adları.</param>
/// <param name="Sheet">Okunan sayfa.</param>
/// <param name="HeaderRow">Başlıkların Excel'deki satırı.</param>
public sealed record ImportColumnsDto(
    IReadOnlyList<string> Sheets, string Sheet, int HeaderRow, IReadOnlyList<ImportColumnDto> Columns);

/// <param name="Index">Sıfırdan başlayan sütun numarası; eşlemede geri gönderilir.</param>
/// <param name="Example">Sütundaki ilk değer, uzun numaraların yalnız son iki hanesiyle (başlıkta da).</param>
/// <param name="Field">Tanınan karşılığı.</param>
public sealed record ImportColumnDto(int Index, string? Header, string? Example, ImportField? Field);

public sealed class ReadImportColumnsQueryValidator : AbstractValidator<ReadImportColumnsQuery>
{
    public ReadImportColumnsQueryValidator()
    {
        RuleFor(x => x.Content).MustBeImportable();
        RuleFor(x => x.HeaderRow).GreaterThan(0).WithName("Başlık satırı");
    }
}

public sealed partial class ReadImportColumnsQueryHandler(ISpreadsheetReader reader)
    : IRequestHandler<ReadImportColumnsQuery, ImportColumnsDto>
{
    /// <summary>Başlığın altından örnek değer için birkaç satır daha okunur.</summary>
    private const int ExampleRows = 10;

    public Task<ImportColumnsDto> Handle(ReadImportColumnsQuery request, CancellationToken cancellationToken)
    {
        var sheets = reader.Read(request.Content, ImportLimits.HeaderSearch + ExampleRows, cancellationToken: cancellationToken)
            .Where(sheet => sheet.Rows.Count > 0).ToList();
        var candidates = sheets.Where(sheet => request.Sheet is null || sheet.Name == request.Sheet)
            .Select(sheet => (Sheet: sheet, Header: FindHeader(sheet, request.HeaderRow)))
            .ToList();
        if (candidates.Count == 0)
        {
            throw ImportFileRules.Rejected("Dosyada dolu bir sayfa bulunamadı.");
        }

        var (chosen, header) = candidates.MaxBy(candidate => Recognized(candidate.Header));
        return Task.FromResult(new ImportColumnsDto(
            [.. sheets.Select(sheet => sheet.Name)], chosen.Name, header.Number, Columns(chosen, header)));
    }

    /// <summary>En çok başlığı tanınan satır; hiçbiri tanınmıyorsa birden çok hücresi dolu ilk satır.</summary>
    private static SheetRow FindHeader(Sheet sheet, int? wanted)
    {
        if (wanted is not null)
        {
            return sheet.Rows.FirstOrDefault(row => row.Number == wanted)
                ?? throw ImportFileRules.Rejected($"{wanted}. satır boş ya da başlık satırı için çok aşağıda.");
        }

        var top = sheet.Rows.Take(ImportLimits.HeaderSearch).ToList();
        var best = top.MaxBy(Recognized)!;
        return Recognized(best) > 0
            ? best
            : top.FirstOrDefault(row => row.Cells.Count(cell => cell.Kind != CellKind.Empty) > 1) ?? top[0];
    }

    private static int Recognized(SheetRow row) =>
        ColumnMatcher.MatchAll(row.Cells.Select(cell => cell.Text)).Count(field => field is not null);

    private static List<ImportColumnDto> Columns(Sheet sheet, SheetRow header)
    {
        var data = sheet.Rows.Where(row => row.Number > header.Number).ToList();
        var width = data.Append(header).Max(row => row.Cells.Count);
        var headers = Enumerable.Range(0, width).Select(column => Shown(header[column])).ToList();
        var fields = ColumnMatcher.MatchAll(headers);

        return [.. Enumerable.Range(0, width)
            .Select(column => new ImportColumnDto(
                column,
                headers[column],
                Shown(data.Select(row => row[column]).FirstOrDefault(cell => cell.Kind != CellKind.Empty)),
                fields[column]))
            .Where(column => column.Header is not null || column.Example is not null)];
    }

    /// <summary>Sütunu tanımaya yeter; TC, IBAN ya da telefonun tamamını ekrana taşımaz.</summary>
    private static string? Shown(SheetCell cell) => cell.Kind switch
    {
        CellKind.Date => cell.Date.ToString("dd.MM.yyyy", TurkishText.Culture),
        CellKind.Boolean => cell.IsTrue ? "DOĞRU" : "YANLIŞ",
        CellKind.Unusable => "(okunamıyor)",
        _ when InputText.Clean(CellReader.Text(cell).Value) is { } text =>
            LongNumber().Replace(text, match => "…" + match.Value[^2..]),
        _ => null,
    };

    [GeneratedRegex(@"\+?(\d[ ]?){9,}\d")]
    private static partial Regex LongNumber();
}
