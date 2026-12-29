using System.Text;

namespace Ekipzen.Infrastructure.Spreadsheets;

/// <summary>
/// Eski Excel biçimi (.xls, BIFF8). Bordro programlarının yükleme şablonları hâlâ bu biçimdedir. Yalnız burada gerekenleri
/// yazar: metin, sayı, tarih, başlık, birleşik hücre.
/// </summary>
/// <remarks>
/// Kendimiz yazıyoruz çünkü bu biçimi yazan yaygın .NET paketinin (NPOI) son sürümü ücretsiz lisanslı değil, ücretsiz son
/// sürümü de sekiz paket daha getiriyor. Biçim: MS-XLS (learn.microsoft.com), okundu: 29.12.2026.
/// </remarks>
public static class XlsWriter
{
    /// <summary>Bir kaydın taşıyabildiği en çok bayt.</summary>
    private const int MaxRecord = 8224;

    /// <summary>Metin tek bir kayda sığmalı; bölünen metin ayrı bir düzen isterdi. Karttaki en uzun alan 500 karakterdir.</summary>
    private const int MaxText = 4000;

    private const int StyleFormats = 15;
    private const int DateFormat = 164;

    /// <summary>Hücre biçimleri, <see cref="CellLook"/> sırasıyla: sayı biçimi ve yazı tipi.</summary>
    private static readonly (int NumberFormat, int Font)[] Looks =
        [(49, 0), (0, 0), (4, 0), (DateFormat, 0), (49, 1), (49, 2)];

    /// <summary>Kalınlık ve renk: olağan, kalın, kalın kırmızı. Dördüncüsü yer tutar; biçim dört numarayı atlar.</summary>
    private static readonly (int Weight, int Color)[] Fonts = [(400, 0x7FFF), (700, 0x7FFF), (700, 10), (400, 0x7FFF)];

    public static byte[] Write(OutputSheet sheet)
    {
        var texts = new SharedTexts(sheet);
        using var book = new MemoryStream();
        using var writer = new BinaryWriter(book, Encoding.Unicode);

        WriteStart(writer, 0x0005);
        Record(writer, 0x0042, (short)1200);
        Record(writer, 0x003D, (short)0, (short)0, (short)0x4000, (short)0x2000, (short)0x38, (short)0, (short)0, (short)1, (short)600);
        WriteLooks(writer);

        // Sayfanın yeri bilinmeden yazılır, sayfa başlayınca doldurulur.
        var sheetPosition = book.Position + 4;
        Record(writer, 0x0085, 0, (short)0, ShortText(sheet.Name));
        texts.Write(writer);
        Record(writer, 0x000A);

        var start = (int)book.Position;
        book.Position = sheetPosition;
        writer.Write(start);
        book.Position = start;
        WriteSheet(writer, sheet, texts);
        writer.Flush();
        return CompoundFile.Wrap("Workbook", book.GetBuffer().AsSpan(0, (int)book.Length));
    }

    private static void WriteStart(BinaryWriter writer, short type) =>
        Record(writer, 0x0809, (short)0x0600, type, (short)0x0DBB, (short)0x07CC, 0x00000041, 0x00000006);

    private static void WriteLooks(BinaryWriter writer)
    {
        foreach (var (weight, color) in Fonts)
        {
            Record(writer, 0x0031, (short)200, (short)0, (short)color, (short)weight, (short)0, (byte)0, (byte)0, (byte)162, (byte)0,
                ShortText("Arial"));
        }

        Record(writer, 0x041E, (short)DateFormat, LongText(@"dd\/mm\/yyyy"));
        for (var i = 0; i < StyleFormats; i++)
        {
            WriteCellFormat(writer, numberFormat: 0, font: 0, isStyle: true);
        }

        WriteCellFormat(writer, numberFormat: 0, font: 0, isStyle: false);
        foreach (var (numberFormat, font) in Looks)
        {
            WriteCellFormat(writer, numberFormat, font, isStyle: false);
        }

        Record(writer, 0x0293, unchecked((short)0x8000), (byte)0, (byte)0xFF);
    }

    private static void WriteCellFormat(BinaryWriter writer, int numberFormat, int font, bool isStyle) =>
        Record(writer, 0x00E0, (short)font, (short)numberFormat, isStyle ? unchecked((short)0xFFF5) : (short)1, (byte)0x20, (byte)0,
            (byte)0, isStyle ? (byte)0xF4 : (byte)0xFC, 0, 0, (short)0x20C0);

    private static short FormatOf(CellLook look) => (short)(StyleFormats + 1 + (int)look);

    private static void WriteSheet(BinaryWriter writer, OutputSheet sheet, SharedTexts texts)
    {
        var width = sheet.Rows.Max(row => row.Count);
        WriteStart(writer, 0x0010);
        for (var column = 0; column < sheet.ColumnWidths.Count; column++)
        {
            Record(writer, 0x007D, (short)column, (short)column, (short)(sheet.ColumnWidths[column] * 256), (short)StyleFormats, (short)0, (short)0);
        }

        Record(writer, 0x0200, 0, sheet.Rows.Count, (short)0, (short)width, (short)0);
        for (var row = 0; row < sheet.Rows.Count; row++)
        {
            Record(writer, 0x0208, (short)row, (short)0, (short)sheet.Rows[row].Count, (short)0xFF, 0, 0x00000100 | (StyleFormats << 16));
        }

        for (var row = 0; row < sheet.Rows.Count; row++)
        {
            WriteCells(writer, row, sheet.Rows[row], texts);
        }

        WriteView(writer, sheet);
        Record(writer, 0x000A);
    }

    private static void WriteCells(BinaryWriter writer, int row, IReadOnlyList<OutputCell> cells, SharedTexts texts)
    {
        for (var column = 0; column < cells.Count; column++)
        {
            var cell = cells[column];
            var format = FormatOf(cell.Look);
            if (cell.Text is { } text)
            {
                Record(writer, 0x00FD, (short)row, (short)column, format, texts.IndexOf(text));
            }
            else if (cell.Number is { } number)
            {
                Record(writer, 0x0203, (short)row, (short)column, format, number);
            }
            else
            {
                Record(writer, 0x0201, (short)row, (short)column, format);
            }
        }
    }

    private static void WriteView(BinaryWriter writer, OutputSheet sheet)
    {
        var isFrozen = sheet.FrozenRows > 0;
        Record(writer, 0x023E, (short)(isFrozen ? 0x06BE : 0x06B6), (short)0, (short)0, 0x40, (short)0, (short)0, 0);
        if (isFrozen)
        {
            Record(writer, 0x0041, (short)0, (short)sheet.FrozenRows, (short)sheet.FrozenRows, (short)0, (byte)2, (byte)0);
        }

        if (sheet.Merged.Count > 0)
        {
            Record(writer, 0x00E5,
                [(short)sheet.Merged.Count, .. sheet.Merged.SelectMany(m => new object[]
                    { (short)m.Row, (short)m.Row, (short)m.FirstColumn, (short)m.LastColumn })]);
        }
    }

    private static byte[] ShortText(string text) => [(byte)text.Length, 1, .. Encoding.Unicode.GetBytes(text)];

    private static byte[] LongText(string text) =>
        [(byte)text.Length, (byte)(text.Length >> 8), 1, .. Encoding.Unicode.GetBytes(text)];

    /// <summary>Kaydın türü, uzunluğu ve alanları. Alanın C# türü dosyadaki boyudur.</summary>
    private static void Record(BinaryWriter writer, int type, params object[] fields)
    {
        writer.Write((ushort)type);
        writer.Write((ushort)fields.Sum(SizeOf));
        foreach (var field in fields)
        {
            WriteField(writer, field);
        }
    }

    private static int SizeOf(object field) => field switch
    {
        byte => 1,
        short => 2,
        int => 4,
        double => 8,
        byte[] bytes => bytes.Length,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    private static void WriteField(BinaryWriter writer, object field)
    {
        switch (field)
        {
            case byte value: writer.Write(value); break;
            case short value: writer.Write(value); break;
            case int value: writer.Write(value); break;
            case double value: writer.Write(value); break;
            case byte[] value: writer.Write(value); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    /// <summary>Kitabın metin tablosu; hücreler metnin kendisini değil buradaki sırasını taşır.</summary>
    private sealed class SharedTexts
    {
        private readonly Dictionary<string, int> _indexes = new(StringComparer.Ordinal);
        private readonly int _uses;

        public SharedTexts(OutputSheet sheet)
        {
            foreach (var text in sheet.Rows.SelectMany(row => row).Select(cell => cell.Text).OfType<string>())
            {
                if (text.Length > MaxText)
                {
                    throw new InvalidOperationException("Hücredeki metin bu biçime sığmayacak kadar uzun.");
                }

                _indexes.TryAdd(text, _indexes.Count);
                _uses++;
            }
        }

        public int IndexOf(string text) => _indexes[text];

        /// <summary>Tablo kayıtlara bölünür; bir metin ikiye bölünmez, sığmıyorsa sonraki kayıtta başlar.</summary>
        public void Write(BinaryWriter writer)
        {
            const int first = 0x00FC;
            const int next = 0x003C;
            var type = first;
            List<object> fields = [_uses, _indexes.Count];
            var size = 8;
            foreach (var text in _indexes.OrderBy(pair => pair.Value).Select(pair => LongText(pair.Key)))
            {
                if (size + text.Length > MaxRecord)
                {
                    Record(writer, type, [.. fields]);
                    (type, size) = (next, 0);
                    fields.Clear();
                }

                fields.Add(text);
                size += text.Length;
            }

            Record(writer, type, [.. fields]);
        }
    }
}
