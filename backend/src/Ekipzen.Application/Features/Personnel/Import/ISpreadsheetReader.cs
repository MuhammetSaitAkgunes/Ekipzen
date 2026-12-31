using Ekipzen.Application.Common;
using FluentValidation;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Excel dosyasını okur. Yorum yapmaz: hangi sütunun ne olduğunu ve kuralları bilmez.</summary>
public interface ISpreadsheetReader
{
    /// <summary>Görünen sayfalar. Boş satırlar atlanır, formüllerin yalnız dosyada kayıtlı sonucu okunur.</summary>
    /// <param name="content">Dosyanın içeriği.</param>
    /// <param name="maxRows">Sayfa başına okunacak dolu satır; fazlası varsa <see cref="Sheet.HasMore"/>.</param>
    /// <param name="sheet">Yazılırsa yalnız bu sayfa okunur.</param>
    /// <param name="cancellationToken">Kişi vazgeçince okuma yarıda kesilir.</param>
    /// <exception cref="ValidationException">Dosya Excel dosyası değil, bozuk, parolalı ya da çok büyük.</exception>
    IReadOnlyList<Sheet> Read(
        byte[] content, int maxRows, string? sheet = null, CancellationToken cancellationToken = default);
}

public sealed record Sheet(string Name, IReadOnlyList<SheetRow> Rows, bool HasMore);

/// <param name="Number">Excel'de görünen satır numarası.</param>
/// <param name="Cells">Baştan başlayarak hücreler; sondaki boşlar bulunmayabilir.</param>
/// <param name="IsHidden">Excel'de süzülmüş ya da gizlenmiş; dosyayı açan kişi bu satırı görmez.</param>
public sealed record SheetRow(int Number, IReadOnlyList<SheetCell> Cells, bool IsHidden = false)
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

    /// <summary>Excel'in kendi DOĞRU/YANLIŞ değeri. Yalnız evet ya da hayır bekleyen sütunda anlamlıdır.</summary>
    Boolean,

    /// <summary>Hata (#YOK), saat, bozuk karakterli ya da çok uzun metin: hiçbir alanın değeri olamaz.</summary>
    Unusable,
}

/// <summary>Hücrenin Excel'deki türü. TC ya da IBAN'ın sayıya dönüp dönmediği yalnız buradan anlaşılır.</summary>
public readonly struct SheetCell
{
    /// <summary>
    /// En uzun alanın dört katı. Dosya aynı metni bir kez taşıyıp binlerce hücrede gösterebilir; sınır olmasa
    /// küçük bir dosyanın yanıtı bellekten taşardı.
    /// </summary>
    private const int LongestText = 2000;

    private SheetCell(CellKind kind, string? text = null, double number = 0, DateTime date = default) =>
        (Kind, Text, Number, Date) = (kind, text, number, date);

    public static SheetCell Unusable { get; } = new(CellKind.Unusable);

    public CellKind Kind { get; }

    public string? Text { get; }

    public double Number { get; }

    public DateTime Date { get; }

    /// <summary>DOĞRU/YANLIŞ hücresinin değeri.</summary>
    public bool IsTrue => Number > 0;

    public static SheetCell Of(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return default;
        }

        return text.Length <= LongestText && InputText.IsReadable(InputText.Clean(text)!) ? new(CellKind.Text, text) : Unusable;
    }

    public static SheetCell Of(double number) => new(CellKind.Number, number: number);

    public static SheetCell Of(bool value) => new(CellKind.Boolean, number: value ? 1 : 0);

    public static SheetCell Of(DateTime date) => new(CellKind.Date, date: date);
}
