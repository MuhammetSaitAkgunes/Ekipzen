namespace Ekipzen.Infrastructure.Spreadsheets;

/// <summary>Yazılacak bir Excel sayfası. Satır ve sütunlar sıfırdan sayılır.</summary>
public sealed record OutputSheet(string Name, IReadOnlyList<IReadOnlyList<OutputCell>> Rows)
{
    /// <summary>Sütunların karakter olarak genişliği; yazılmayan sütun olağan genişliktedir.</summary>
    public IReadOnlyList<int> ColumnWidths { get; init; } = [];

    public IReadOnlyList<MergedCells> Merged { get; init; } = [];

    /// <summary>Kaydırırken yerinde duran üst satırlar.</summary>
    public int FrozenRows { get; init; }

    /// <summary>Hücreler kişisel bilgi taşır; metne çevrilince hiçbiri yazılmaz.</summary>
    public override string ToString() => $"{nameof(OutputSheet)} {Name}";
}

/// <summary>Bir satırda birleştirilen sütunlar, ikisi de dahil.</summary>
public sealed record MergedCells(int Row, int FirstColumn, int LastColumn);

/// <summary>
/// Tek bir hücre: metin, sayı ya da tarih. Metin her zaman metin olarak yazılır; "=" ile başlayan bir ad da formül
/// olmaz, çünkü formül yazan bir yol yoktur.
/// </summary>
public readonly record struct OutputCell
{
    private OutputCell(string? text, double? number, CellLook look) =>
        (Text, Number, Look) = (string.IsNullOrEmpty(text) ? null : text, number, look);

    public string? Text { get; }

    /// <summary>Tarihler de Excel'in gün sayısıyla buradadır.</summary>
    public double? Number { get; }

    public CellLook Look { get; }

    public static OutputCell Of(string? text) => new(text, null, CellLook.Text);

    public static OutputCell Of(decimal? number) => new(null, (double?)number, CellLook.Number);

    public static OutputCell Amount(decimal? amount) => new(null, (double?)amount, CellLook.Amount);

    public static OutputCell Of(DateOnly? date) => new(null, date?.ToDateTime(default).ToOADate(), CellLook.Date);

    public static OutputCell Header(string text) => new(text, null, CellLook.Header);

    /// <summary>Doldurulması zorunlu sütunun başlığı, kırmızı.</summary>
    public static OutputCell RequiredHeader(string text) => new(text, null, CellLook.RequiredHeader);

    public override string ToString() => nameof(OutputCell);
}

/// <summary>Hücrenin biçimi ve görünüşü.</summary>
public enum CellLook
{
    Text,
    Number,

    /// <summary>İki ondalıklı.</summary>
    Amount,

    /// <summary>gg/aa/yyyy</summary>
    Date,
    Header,
    RequiredHeader,
}
