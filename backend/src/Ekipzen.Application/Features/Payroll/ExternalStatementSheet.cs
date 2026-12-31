using System.Globalization;
using System.Text.RegularExpressions;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll.Payslips;

namespace Ekipzen.Application.Features.Payroll;

/// <summary>
/// Müşavirin programındaki bordronun Excel sayfası: Ekipzen'in şablonu ya da sütun başlıkları tanınan başka bir dosya.
/// </summary>
/// <remarks>Hiçbir programın dosya biçimini bilmez. Yeni bir başlık yazımı yalnız buradaki listeye eklenir.</remarks>
public static partial class ExternalStatementSheet
{
    public const string EmployeeNumber = "Personel no";
    public const string FullName = "Ad soyad";

    /// <summary>Kalemin şablondaki adı; ardından tanınan öteki yazımları.</summary>
    private static readonly (StatementLine Line, string[] Headers)[] Lines =
    [
        (StatementLine.GrossPay, ["Brüt kazanç", "Brüt", "Brüt toplam", "Toplam brüt", "Brüt ücret toplamı"]),
        (StatementLine.PremiumBase, ["SGK matrahı", "Prim matrahı", "Prime esas kazanç", "SSK matrahı"]),
        (StatementLine.EmployeePremium, ["SGK işçi payı", "SGK işçi", "SSK işçi payı", "SSK işçi", "İşçi sigorta payı"]),
        (StatementLine.EmployeeUnemployment, ["İşsizlik işçi payı", "İşsizlik işçi", "İşçi işsizlik payı"]),
        (StatementLine.TaxBase, ["Gelir vergisi matrahı", "GV matrahı", "Vergi matrahı"]),
        (StatementLine.CumulativeTaxBase, ["Yıl içi vergi matrahı", "Kümülatif vergi matrahı", "Kümülatif GV matrahı", "Toplam vergi matrahı"]),
        (StatementLine.IncomeTaxExemption, ["Asgari ücret gelir vergisi istisnası", "Gelir vergisi istisnası", "Asgari ücret GV istisnası"]),
        (StatementLine.IncomeTax, ["Kesilen gelir vergisi", "Gelir vergisi", "Ödenecek gelir vergisi"]),
        (StatementLine.StampTaxExemption, ["Asgari ücret damga vergisi istisnası", "Damga vergisi istisnası"]),
        (StatementLine.StampTax, ["Kesilen damga vergisi", "Damga vergisi", "Ödenecek damga vergisi"]),
        (StatementLine.NetPay, ["Net ücret", "Net"]),
        (StatementLine.Garnishments, ["İcra ve nafaka kesintisi", "İcra", "İcra kesintisi"]),
        (StatementLine.OtherDeductions, ["Avans ve öteki kesintiler", "Avans", "Özel kesintiler", "Diğer kesintiler"]),
        (StatementLine.AmountPayable, ["Net ödenen", "Ödenecek net", "Net ödenecek", "Ele geçen"]),
        (StatementLine.EmployerPremium, ["SGK işveren payı", "SGK işveren", "SSK işveren payı", "SSK işveren"]),
        (StatementLine.EmployerUnemployment, ["İşsizlik işveren payı", "İşsizlik işveren", "İşveren işsizlik payı"]),
    ];

    private static readonly Dictionary<string, StatementLine> ByHeader = Lines
        .SelectMany(l => l.Headers.Select(header => (Key: TurkishText.Key(header), l.Line))).ToDictionary(l => l.Key, l => l.Line);

    private static readonly HashSet<string> NumberHeaders = [TurkishText.Key(EmployeeNumber)];

    private static readonly HashSet<string> NameHeaders = [TurkishText.Key(FullName)];

    private static readonly HashSet<string> NationalIdHeaders =
        [.. new[] { "TC", "TC No", "TC Kimlik No", "TC Kimlik Numarası", "TCKN", "Kimlik No" }.Select(TurkishText.Key)];

    /// <summary>Şablonun kalem sütunları, ekrandaki sırayla.</summary>
    public static IReadOnlyList<string> LineHeaders { get; } = [.. Lines.Select(l => l.Headers[0])];

    /// <returns>Dolu satırlar. Tutarı hiç yazılmamış satır atlanır: şablonda herkes vardır, hepsi doldurulmayabilir.</returns>
    public static IReadOnlyList<ParsedExternalRow> Read(Sheet sheet)
    {
        var header = sheet.Rows.Take(ImportLimits.HeaderSearch).MaxBy(row => ReadColumns(row).Lines.Count);
        var columns = header is null ? null : ReadColumns(header);
        if (columns is not { Lines.Count: > 0 })
        {
            throw ImportFileRules.Rejected("Dosyada tanınan bir bordro kalemi bulunamadı. Şablonu indirip onu doldurun.");
        }

        if (columns.Repeated is { } repeated)
        {
            throw ImportFileRules.Rejected(
                $"\"{repeated.First}\" ve \"{repeated.Second}\" sütunları aynı kalem sayılıyor; hangisinin doğru olduğu bilinemiyor. Yanlış olan sütunu silip yeniden yükleyin.");
        }

        if (columns.NationalId is null && (columns.EmployeeNumber is null || columns.FullName is null))
        {
            throw ImportFileRules.Rejected(
                $"Dosyada \"TC kimlik no\" sütunu ya da \"{EmployeeNumber}\" ile \"{FullName}\" sütunları yok; satırların kimin olduğu bilinemiyor.");
        }

        return [.. sheet.Rows.Where(row => row.Number > header!.Number).Select(row => ParseRow(row, columns)).OfType<ParsedExternalRow>()];
    }

    private static ParsedExternalRow? ParseRow(SheetRow row, Columns columns)
    {
        var cells = columns.Lines.Select(c => (c.Value, Amount: CellReader.Amount(row[c.Key]))).Where(c => c.Amount != default).ToList();
        if (cells.Count == 0)
        {
            return null;
        }

        var (person, unknown) = ReadPerson(row, columns);
        var problem = unknown ?? (cells.Exists(cell => cell.Amount.Problem is not null)
            ? "Tutarlardan biri okunamadı. 12.345,67 biçiminde, eksi olmadan yazın."
            : null);
        return new ParsedExternalRow(row.Number, problem, person with
        {
            Amounts = cells.Where(cell => cell.Amount.Problem is null).ToDictionary(cell => cell.Value, cell => cell.Amount.Value!.Value),
        });
    }

    /// <summary>
    /// TC varsa kişi ondan bulunur. Personel no başka bir programın kendi numarası da olabilir; tek başına yetmez, yanındaki ad
    /// da tutmalıdır.
    /// </summary>
    private static (ExternalRow Person, string? Problem) ReadPerson(SheetRow row, Columns columns)
    {
        var name = columns.FullName is { } f ? CellReader.Text(row[f]).Value : null;
        if (columns.NationalId is { } c && InputText.Compact(CellReader.NationalId(row[c]).Value) is { Length: IdentityNumbers.NationalIdLength } nationalId)
        {
            return (new ExternalRow(null, name, nationalId), null);
        }

        var number = columns.EmployeeNumber is { } n ? CellReader.Text(row[n]).Value : null;
        return name is not null && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var employeeId)
            ? (new ExternalRow(employeeId, name, null), null)
            : (new ExternalRow(null, null, null), "Satırın kimin olduğu okunamadı. Personel no ile ad soyad ya da 11 haneli TC kimlik no yazılmalı.");
    }

    private static Columns ReadColumns(SheetRow row)
    {
        var headers = row.Cells.Select((cell, index) => (Text: Notes().Replace(cell.Text ?? string.Empty, string.Empty).Trim(), Index: index))
            .Select(h => (Key: TurkishText.Key(h.Text), h.Text, h.Index)).ToList();
        var lines = headers.Where(h => ByHeader.ContainsKey(h.Key)).ToLookup(h => ByHeader[h.Key]);
        return new Columns(
            Find(NumberHeaders), Find(NameHeaders), Find(NationalIdHeaders), lines.ToDictionary(l => l.First().Index, l => l.Key))
        {
            Repeated = lines.Where(l => l.Count() > 1).Select(l => ((string, string)?)(l.First().Text, l.ElementAt(1).Text)).FirstOrDefault(),
        };

        int? Find(HashSet<string> names) => headers.Where(h => names.Contains(h.Key)).Select(h => (int?)h.Index).FirstOrDefault();
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Notes();

    private sealed record Columns(int? EmployeeNumber, int? FullName, int? NationalId, IReadOnlyDictionary<int, StatementLine> Lines)
    {
        /// <summary>Aynı kaleme denk gelen iki sütunun başlıkları.</summary>
        public (string First, string Second)? Repeated { get; init; }
    }
}

/// <param name="Number">Excel'deki satır numarası.</param>
/// <param name="Problem">Satır okunamadıysa nedeni.</param>
public sealed record ParsedExternalRow(int Number, string? Problem, ExternalRow Row);
