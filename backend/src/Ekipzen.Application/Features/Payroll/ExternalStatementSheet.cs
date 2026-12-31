using System.Globalization;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll.Payslips;

namespace Ekipzen.Application.Features.Payroll;

/// <summary>
/// Müşavirin programındaki bordronun Excel sayfası: Ekipzen'in şablonu, sütun başlıkları tanınan başka bir dosya ya da bir
/// programın kendi dökümü (<see cref="IExternalStatementFormat"/>).
/// </summary>
/// <remarks>
/// Hiçbir programın dosya biçimini bilmez. Herkesin kullandığı yeni bir başlık yazımı yalnız buradaki listeye, bir programın
/// kısaltması onun kendi sınıfına eklenir.
/// </remarks>
public static class ExternalStatementSheet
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
        (StatementLine.EmployerPremiumAndUnemployment, ["SGK ve işsizlik işveren payı", "İşveren payları toplamı", "Toplam işveren payı"]),
    ];

    private static readonly StatementHeaders General = StatementHeaders.Of(
        [], [.. Lines.SelectMany(l => l.Headers.Select(header => (l.Line, header)))], []);

    private static readonly HashSet<string> NumberHeaders = [TurkishText.Key(EmployeeNumber)];

    private static readonly HashSet<string> NameHeaders = [.. new[] { FullName, "Adı soyadı" }.Select(TurkishText.Key)];

    private static readonly HashSet<string> NationalIdHeaders =
        [.. new[] { "TC", "TC No", "TC Kimlik No", "TC Kimlik Numarası", "TCKN", "Kimlik No" }.Select(TurkishText.Key)];

    /// <summary>Kişinin değil, sayfanın toplamı olan satırın yazısı.</summary>
    private static readonly HashSet<string> TotalLabels =
        [.. new[] { "Toplam", "Toplamlar", "Genel toplam", "Ara toplam", "Sayfa toplamı" }.Select(TurkishText.Key)];

    /// <summary>Şablonun kalem sütunları, ekrandaki sırayla.</summary>
    public static IReadOnlyList<string> LineHeaders { get; } = [.. Lines.Select(l => l.Headers[0])];

    /// <summary>Şablonu ya da genel başlıklı bir sayfayı okur.</summary>
    /// <remarks>Tutarı hiç yazılmamış satır atlanır: şablonda herkes vardır, hepsi doldurulmayabilir. Toplam satırı da kişi değildir.</remarks>
    public static ParsedExternalSheet Read(Sheet sheet)
    {
        var header = sheet.Rows.Take(ImportLimits.HeaderSearch).MaxBy(row => ReadColumns(row, General).Lines.Count);
        var columns = header is null ? null : ReadColumns(header, General);
        return columns is { Lines.Count: > 0 }
            ? Read(sheet, header!, columns)
            : throw ImportFileRules.Rejected("Dosyada tanınan bir bordro kalemi bulunamadı. Şablonu indirip onu doldurun.");
    }

    /// <summary>Sayfayı bir programın dökümü olarak okur.</summary>
    /// <returns>Sayfa o programın değilse <c>null</c>.</returns>
    internal static ParsedExternalSheet? TryRead(Sheet sheet, StatementHeaders format) =>
        sheet.Rows.Take(ImportLimits.HeaderSearch).FirstOrDefault(row => format.Recognizes(row.Cells.Select(cell => ReadHeader(cell).Key))) is { } header
            ? Read(sheet, header, ReadColumns(header, format))
            : null;

    private static ParsedExternalSheet Read(Sheet sheet, SheetRow header, Columns columns)
    {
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

        return new ParsedExternalSheet(
            [.. sheet.Rows.Where(row => row.Number > header.Number).Select(row => ParseRow(row, columns)).OfType<ParsedExternalRow>()],
            StatedMonths.In(sheet, header), sheet.HasMore);
    }

    private static ParsedExternalRow? ParseRow(SheetRow row, Columns columns)
    {
        var cells = columns.Lines.Select(c => (c.Value, Amount: CellReader.Amount(row[c.Key]))).Where(c => c.Amount != default).ToList();
        if (cells.Count == 0)
        {
            return null;
        }

        var (person, unknown) = ReadPerson(row, columns);
        if (person.NationalId is null && row.Cells.Any(cell => TotalLabels.Contains(ReadHeader(cell).Key)))
        {
            return null;
        }

        var problem = unknown ?? (cells.Exists(cell => cell.Amount.Problem is not null)
            ? "Tutarlardan biri okunamadı. 12.345,67 biçiminde, eksi olmadan yazın."
            : null);
        return new ParsedExternalRow(row.Number, person with
        {
            Problem = problem,
            Amounts = cells.Where(cell => cell.Amount.Problem is null).ToDictionary(cell => cell.Value, cell => cell.Amount.Value!.Value),
        })
        {
            Remark = columns.Remarks.Where(c => CellReader.Amount(row[c.Key]) is { Problem: not null } or { Value: > 0m })
                .Select(c => c.Value).FirstOrDefault(),
        };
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

    private static Columns ReadColumns(SheetRow row, StatementHeaders known)
    {
        var headers = row.Cells.Select((cell, index) => (Header: ReadHeader(cell), Index: index)).Where(h => h.Header.Key.Length > 0).ToList();
        var lines = headers.Where(h => known.Lines.ContainsKey(h.Header.Key)).ToLookup(h => known.Lines[h.Header.Key]);
        return new Columns(
            Find(NumberHeaders), Find(NameHeaders), Find(NationalIdHeaders), lines.ToDictionary(l => l.First().Index, l => l.Key),
            headers.Where(h => known.Remarks.ContainsKey(h.Header.Key)).ToDictionary(h => h.Index, h => known.Remarks[h.Header.Key]))
        {
            Repeated = lines.Where(l => l.Count() > 1)
                .Select(l => ((string, string)?)(l.First().Header.Text, l.ElementAt(1).Header.Text)).FirstOrDefault(),
        };

        int? Find(HashSet<string> names) => headers.Where(h => names.Contains(h.Header.Key)).Select(h => (int?)h.Index).FirstOrDefault();
    }

    /// <summary>Parantez içindeki açıklama ("Net (TL)") başlığın adından sayılmaz.</summary>
    private static (string Key, string Text) ReadHeader(SheetCell cell)
    {
        var text = CellReader.WithoutNotes(cell.Text ?? string.Empty).Trim();
        return (TurkishText.Key(text), text);
    }

    private sealed record Columns(
        int? EmployeeNumber, int? FullName, int? NationalId, IReadOnlyDictionary<int, StatementLine> Lines,
        IReadOnlyDictionary<int, string> Remarks)
    {
        /// <summary>Aynı kaleme denk gelen iki sütunun başlıkları.</summary>
        public (string First, string Second)? Repeated { get; init; }
    }
}

/// <summary>Bir biçimin başlıkları, <see cref="TurkishText.Key"/> anahtarlarıyla.</summary>
internal sealed record StatementHeaders(
    IReadOnlySet<string> Signature, IReadOnlyDictionary<string, StatementLine> Lines, IReadOnlyDictionary<string, string> Remarks)
{
    public static StatementHeaders Of(IExternalStatementFormat format) => Of(format.Signature, format.Lines, format.Remarks);

    public static StatementHeaders Of(
        IReadOnlyList<string> signature, IReadOnlyList<(StatementLine Line, string Header)> lines,
        IReadOnlyList<(string Header, string Remark)> remarks) => new(
        signature.Select(TurkishText.Key).ToHashSet(), lines.ToDictionary(l => TurkishText.Key(l.Header), l => l.Line),
        remarks.ToDictionary(r => TurkishText.Key(r.Header), r => r.Remark));

    public bool Recognizes(IEnumerable<string> headers) => Signature.IsSubsetOf(headers);
}

/// <param name="Rows">Tutarı yazılmış satırlar.</param>
/// <param name="Months">Sayfada yazan aylar, ilk günleriyle; ay yazmıyorsa boş.</param>
/// <param name="HasMore">Sayfa okunabilen satırdan uzun.</param>
public sealed record ParsedExternalSheet(IReadOnlyList<ParsedExternalRow> Rows, IReadOnlyCollection<DateOnly> Months, bool HasMore);

/// <param name="Number">Excel'deki satır numarası.</param>
public sealed record ParsedExternalRow(int Number, ExternalRow Row)
{
    /// <summary>Satır okunamadıysa nedeni.</summary>
    public string? Problem => Row.Problem;

    /// <summary>Satır okundu, ama karşılaştırılamayan bir sütunu dolu.</summary>
    public string? Remark { get; init; }
}
