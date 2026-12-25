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
public sealed class ExcelFileReader(ILogger<ExcelFileReader> logger) : ISpreadsheetReader
{
    /// <summary>.xlsx bir zip'tir; küçük bir dosya bellekte çok büyüyebilir.</summary>
    private const int MaxUnpackedBytes = 25 * 1024 * 1024;

    /// <summary>
    /// Boş yerler de okunurken zaman alır: son hücresine tek değer yazılmış 1 KB'lık bir sayfa 17 milyar yerdir.
    /// Bu sınır, bir milyon satırı biçimlenmiş olağan bir listeye yeter.
    /// </summary>
    private const long MaxCellSlots = 100_000_000;

    private const int MaxColumns = 100;

    private const string TooLarge =
        "Dosyanın içeriği çok büyük. Yalnız personel listesini yeni bir dosyaya kopyalayıp onu seçin.";

    private const string Unreadable = "Dosya okunamadı. Excel'de açıp .xlsx olarak farklı kaydedin ve yeniden seçin.";

    static ExcelFileReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public IReadOnlyList<Sheet> Read(byte[] content, int maxRows, string? sheet = null)
    {
        try
        {
            EnsureUnpackedSize(content);
            using var reader = ExcelReaderFactory.CreateReader(new MemoryStream(content, writable: false));
            return ReadSheets(reader, maxRows, sheet);
        }
        catch (InvalidPasswordException)
        {
            throw ImportFileRules.Rejected("Dosya parolalı. Parolasını kaldırıp yeniden seçin.");
        }
        catch (Exception ex) when (ex is not (ValidationException or OutOfMemoryException))
        {
            // Bozuk dosyada paketin her yerinden başka bir istisna çıkabilir. Metni hücre değeri taşıyabilir, yazılmaz.
            logger.LogWarning("Excel dosyası okunamadı: {ExceptionType}", ex.GetType().Name);
            throw ImportFileRules.Rejected(Unreadable);
        }
    }

    /// <summary>Boyut zip'in kendi beyanından okunmaz, açılarak sayılır.</summary>
    private static void EnsureUnpackedSize(byte[] content)
    {
        if (!content.AsSpan().StartsWith("PK"u8))
        {
            return;
        }

        using var archive = new ZipArchive(new MemoryStream(content, writable: false));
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

    private static List<Sheet> ReadSheets(IExcelDataReader reader, int maxRows, string? wanted)
    {
        var sheets = new List<Sheet>();
        var slots = 0L;
        do
        {
            if (wanted is null ? reader.VisibleState == "visible" : reader.Name == wanted)
            {
                slots += (long)reader.RowCount * reader.FieldCount;
                if (slots > MaxCellSlots)
                {
                    throw ImportFileRules.Rejected(TooLarge);
                }

                sheets.Add(ReadSheet(reader, maxRows));
            }
        }
        while (reader.NextResult());

        return sheets;
    }

    private static Sheet ReadSheet(IExcelDataReader reader, int maxRows)
    {
        var rows = new List<SheetRow>();
        for (var number = 1; reader.Read(); number++)
        {
            var cells = ReadCells(reader);
            if (cells.Count == 0)
            {
                continue;
            }

            if (rows.Count == maxRows)
            {
                return new Sheet(reader.Name, rows, HasMore: true);
            }

            rows.Add(new SheetRow(number, cells));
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
        _ => SheetCell.Unusable,
    };
}
