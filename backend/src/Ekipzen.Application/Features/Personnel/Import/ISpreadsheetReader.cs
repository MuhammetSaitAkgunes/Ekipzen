using FluentValidation;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Excel dosyasını okur. Yorum yapmaz: hangi sütunun ne olduğunu ve kuralları bilmez.</summary>
public interface ISpreadsheetReader
{
    /// <summary>Görünen sayfalar. Boş satırlar atlanır, formüllerin yalnız dosyada kayıtlı sonucu okunur.</summary>
    /// <param name="content">Dosyanın içeriği.</param>
    /// <param name="maxRows">Sayfa başına okunacak dolu satır; fazlası varsa <see cref="Sheet.HasMore"/>.</param>
    /// <param name="sheet">Yazılırsa yalnız bu sayfa okunur.</param>
    /// <exception cref="ValidationException">Dosya Excel dosyası değil, bozuk, parolalı ya da çok büyük.</exception>
    IReadOnlyList<Sheet> Read(byte[] content, int maxRows, string? sheet = null);
}

public sealed record Sheet(string Name, IReadOnlyList<SheetRow> Rows, bool HasMore);

/// <param name="Number">Excel'de görünen satır numarası.</param>
/// <param name="Cells">Baştan başlayarak hücreler; sondaki boşlar bulunmayabilir.</param>
public sealed record SheetRow(int Number, IReadOnlyList<SheetCell> Cells)
{
    public SheetCell this[int column] => column < Cells.Count ? Cells[column] : default;

    /// <summary>Satırda TC ve IBAN olabilir.</summary>
    public override string ToString() => nameof(SheetRow);
}

public enum CellKind
{
    Empty,
    Text,
    Number,
    Date,

    /// <summary>Hata (#YOK), DOĞRU/YANLIŞ ya da saat: hiçbir alanın değeri olamaz.</summary>
    Unusable,
}

/// <summary>Hücrenin Excel'deki türü. TC ya da IBAN'ın sayıya dönüp dönmediği yalnız buradan anlaşılır.</summary>
public readonly struct SheetCell
{
    private SheetCell(CellKind kind, string? text = null, double number = 0, DateTime date = default) =>
        (Kind, Text, Number, Date) = (kind, text, number, date);

    public static SheetCell Unusable { get; } = new(CellKind.Unusable);

    public CellKind Kind { get; }

    public string? Text { get; }

    public double Number { get; }

    public DateTime Date { get; }

    public static SheetCell Of(string text) => string.IsNullOrWhiteSpace(text) ? default : new(CellKind.Text, text);

    public static SheetCell Of(double number) => new(CellKind.Number, number: number);

    public static SheetCell Of(DateTime date) => new(CellKind.Date, date: date);
}
