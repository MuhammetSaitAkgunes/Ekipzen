using Ekipzen.Application.Features.Personnel.Import;

namespace Ekipzen.Application.Features.Payroll;

/// <summary>
/// Müşavirin programından gelen Excel dosyası. Önce tanınan programların biçimi aranır, yoksa şablon ya da genel başlıklı bir
/// dosya sayılır: aynı başlık iki programda başka anlama gelebilir.
/// </summary>
public sealed class ExternalStatementFile(ISpreadsheetReader reader, IEnumerable<IExternalStatementFormat> formats)
{
    private readonly List<StatementHeaders> _formats = [.. formats.Select(StatementHeaders.Of)];

    /// <param name="content">Dosyanın içeriği.</param>
    /// <param name="month">Ekranda açık ayın ilk günü. Dosyada başka bir ay yazıyorsa dosya reddedilir.</param>
    /// <param name="cancellationToken">İptal.</param>
    public IReadOnlyList<ParsedExternalRow> Read(byte[] content, DateOnly month, CancellationToken cancellationToken)
    {
        var sheets = reader.Read(content, ImportLimits.HeaderSearch + ImportLimits.Rows, cancellationToken: cancellationToken)
            .Where(sheet => sheet.Rows.Count > 0).ToList();
        if (sheets.Count == 0)
        {
            throw ImportFileRules.Rejected("Dosyada dolu bir sayfa bulunamadı.");
        }

        var recognized = sheets.SelectMany(Recognize).ToList();
        var candidates = recognized.Count > 0 ? recognized : [ExternalStatementSheet.Read(sheets[0])];
        var filled = candidates.Where(sheet => sheet.Rows.Count > 0).ToList();
        return filled switch
        {
            [] => throw ImportFileRules.Rejected("Dosyada tutarı yazılmış bir satır yok."),
            [{ HasMore: true }] => throw ImportFileRules.Rejected($"Bir seferde en çok {ImportLimits.Rows} satır okunabilir. Dosyayı bölün."),
            [var sheet] => Of(sheet, month),
            _ => throw ImportFileRules.Rejected(
                "Dosyanın birden çok sayfasında bordro var; hangisinin bu ayın olduğu bilinemiyor. Her sayfayı kendi dosyasıyla yükleyin."),
        };
    }

    private IEnumerable<ParsedExternalSheet> Recognize(Sheet sheet) =>
        _formats.Select(format => ExternalStatementSheet.TryRead(sheet, format)).OfType<ParsedExternalSheet>().Take(1);

    private static IReadOnlyList<ParsedExternalRow> Of(ParsedExternalSheet sheet, DateOnly month) =>
        sheet.Months.Count == 0 || sheet.Months.Contains(month)
            ? sheet.Rows
            : throw ImportFileRules.Rejected(
                $"Dosyada {string.Join(", ", sheet.Months.Order().Select(Name))} yazıyor, ekranda ise {Name(month)} açık. Doğru ayı açın ya da bu ayın dosyasını yükleyin.");

    private static string Name(DateOnly month) => month.ToString("MMMM yyyy", Common.TurkishText.Culture);
}
