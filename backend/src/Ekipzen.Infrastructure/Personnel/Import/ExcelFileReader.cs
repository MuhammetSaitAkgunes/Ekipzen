using System.IO.Compression;
using System.Text;
using Ekipzen.Application.Features.Personnel.Import;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Personnel.Import;

/// <summary>
/// .xlsx ve .xls okur. Paket dosyayı satır satır okur ve formül hesaplamaz; sınırlar burada konur, çünkü
/// dosya güvenilmeyen bir girdidir.
/// </summary>
public sealed class ExcelFileReader(TimeProvider clock, ILogger<ExcelFileReader> logger) : ISpreadsheetReader
{
    /// <summary>.xlsx bir zip'tir; küçük bir dosya bellekte çok büyüyebilir.</summary>
    private const int MaxUnpackedBytes = 25 * 1024 * 1024;

    /// <summary>
    /// Boş yerler de okunurken zaman alır: son hücresine tek değer yazılmış 1 KB'lık bir sayfa 17 milyar yerdir.
    /// Bu sınır, bir milyon satırı biçimlenmiş olağan bir listeye yeter.
    /// </summary>
    private const long MaxCellSlots = 100_000_000;

    private const int MaxColumns = 100;

    /// <summary>
    /// Olağan bir liste saniyenin onda birinde okunur. Yukarıdaki sınırlara uyup yine de işlemciyi tutan dosya
    /// (aynı büyük sayfayı onlarca kez gösteren gibi) burada kesilir.
    /// </summary>
    private static readonly TimeSpan MaxReadingTime = TimeSpan.FromSeconds(5);

    private const string TooLarge =
        "Dosyanın içeriği çok büyük. Yalnız personel listesini yeni bir dosyaya kopyalayıp onu seçin.";

    private const string Unreadable = "Dosya okunamadı. Excel'de açıp .xlsx olarak farklı kaydedin ve yeniden seçin.";

    static ExcelFileReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public IReadOnlyList<Sheet> Read(
        byte[] content, int maxRows, string? sheet = null, CancellationToken cancellationToken = default)
    {
        var limit = new ReadingLimit(MaxReadingTime, clock, cancellationToken);
        try
        {
            EnsureUnpackedSize(content, limit);
            using var reader = ExcelReaderFactory.CreateReader(new LimitedStream(content, limit));
            return ReadSheets(reader, maxRows, sheet, limit);
        }
        catch (InvalidPasswordException)
        {
            throw ImportFileRules.Rejected("Dosya parolalı. Parolasını kaldırıp yeniden seçin.");
        }
        catch (Exception ex) when (ex is not (ValidationException or OperationCanceledException or OutOfMemoryException))
        {
            // Bozuk dosyada paketin her yerinden başka bir istisna çıkabilir. Metni hücre değeri taşıyabilir, yazılmaz.
            logger.LogWarning("Excel dosyası okunamadı: {ExceptionType}", ex.GetType().Name);
            throw ImportFileRules.Rejected(Unreadable);
        }
    }

    /// <summary>Boyut zip'in kendi beyanından okunmaz, açılarak sayılır.</summary>
    private static void EnsureUnpackedSize(byte[] content, ReadingLimit limit)
    {
        if (!content.AsSpan().StartsWith("PK"u8))
        {
            return;
        }

        using var archive = new ZipArchive(new LimitedStream(content, limit));
        var buffer = new byte[81920];
        var total = 0L;
        foreach (var entry in archive.Entries)
        {
            using var stream = entry.Open();
            for (int read; (read = stream.Read(buffer)) > 0;)
            {
                total += read;
                if (total > MaxUnpackedBytes)
                {
                    throw ImportFileRules.Rejected(TooLarge);
                }
            }
        }
    }

    private static List<Sheet> ReadSheets(IExcelDataReader reader, int maxRows, string? wanted, ReadingLimit limit)
    {
        var sheets = new List<Sheet>();
        var slots = 0L;
        do
        {
            if (wanted is null ? reader.VisibleState == "visible" : reader.Name == wanted)
            {
                // Bozuk bir sayfa hiç sütunu olmayan milyarlarca satır bildirebilir; onları geçmek de zaman alır.
                slots += (long)reader.RowCount * Math.Max(reader.FieldCount, 1);
                if (slots > MaxCellSlots)
                {
                    throw ImportFileRules.Rejected(TooLarge);
                }

                sheets.Add(ReadSheet(reader, maxRows, limit));
            }
        }
        while (reader.NextResult());

        // Excel buna izin vermez, dosyayı üreten başka bir program verebilir. Hangisinin istendiği bilinemez.
        return sheets.DistinctBy(sheet => sheet.Name).Count() == sheets.Count
            ? sheets
            : throw ImportFileRules.Rejected("Dosyada aynı adlı birden çok sayfa var. Adlarını değiştirip yeniden seçin.");
    }

    private static Sheet ReadSheet(IExcelDataReader reader, int maxRows, ReadingLimit limit)
    {
        var rows = new List<SheetRow>();
        for (var number = 1; reader.Read(); number++)
        {
            limit.Check();
            var cells = ReadCells(reader);
            if (cells.Count == 0)
            {
                continue;
            }

            if (rows.Count == maxRows)
            {
                return new Sheet(reader.Name, rows, HasMore: true);
            }

            rows.Add(new SheetRow(number, cells, IsHidden: reader.RowHeight == 0));
        }

        return new Sheet(reader.Name, rows, HasMore: false);
    }

    private static List<SheetCell> ReadCells(IExcelDataReader reader)
    {
        var cells = new List<SheetCell>();
        for (var column = 0; column < Math.Min(reader.FieldCount, MaxColumns); column++)
        {
            if (ReadCell(reader, column) is { Kind: not CellKind.Empty } cell)
            {
                // Aradaki boşlar yer tutar, sondakiler hiç yazılmaz.
                cells.AddRange(Enumerable.Repeat(default(SheetCell), column - cells.Count));
                cells.Add(cell);
            }
        }

        return cells;
    }

    private static SheetCell ReadCell(IExcelDataReader reader, int column) => reader.GetValue(column) switch
    {
        null => reader.GetCellError(column) is null ? default : SheetCell.Unusable,
        string text => SheetCell.Of(text),
        double number => SheetCell.Of(number),
        int number => SheetCell.Of(number),
        DateTime date => SheetCell.Of(date),
        bool value => SheetCell.Of(value),
        _ => SheetCell.Unusable,
    };
}
