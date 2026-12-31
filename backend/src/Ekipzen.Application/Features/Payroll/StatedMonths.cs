using System.Globalization;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Personnel.Import;

namespace Ekipzen.Application.Features.Payroll;

/// <summary>Dökümün hangi ayın olduğunu başlığının üstündeki satırlardan ve sayfanın adından okur.</summary>
public static class StatedMonths
{
    private static readonly Dictionary<string, int> MonthNames = Enumerable.Range(1, 12)
        .ToDictionary(month => TurkishText.Key(TurkishText.Culture.DateTimeFormat.GetMonthName(month)));

    /// <summary>Sağındaki hücrede ayın yazdığı etiketler.</summary>
    private static readonly HashSet<string> Labels =
        [.. new[] { "Ay / Yıl", "Yıl / Ay", "Dönem", "Dönemi", "Bordro dönemi", "Bordro ayı", "Ait olduğu ay", "Ay" }.Select(TurkishText.Key)];

    /// <summary>Ayın, dosyada da okunabilen adı: "Kasım 2026".</summary>
    public static string Name(DateOnly month) => month.ToString("MMMM yyyy", TurkishText.Culture);

    /// <returns>
    /// Etiketinin yanında yazan aylar; etiket yoksa metinlerde ve sayfa adında geçenler. Ay yazmıyorsa boştur.
    /// </returns>
    public static IReadOnlyCollection<DateOnly> In(Sheet sheet, SheetRow header)
    {
        var top = sheet.Rows.Where(row => row.Number < header.Number).ToList();
        var labeled = top.SelectMany(NextToLabel).SelectMany(cell => Find(cell, isDate: true)).ToHashSet();
        return labeled.Count > 0
            ? labeled
            : top.SelectMany(row => row.Cells).Select(cell => cell.Text).Append(sheet.Name).SelectMany(text => Find(text, isDate: false)).ToHashSet();
    }

    private static IEnumerable<string?> NextToLabel(SheetRow row) => row.Cells
        .Index().Where(c => Labels.Contains(TurkishText.Key(c.Item.Text)))
        .Select(c => row.Cells.Skip(c.Index + 1).Select(cell => cell.Text).FirstOrDefault(text => TurkishText.Key(text).Length > 0));

    /// <param name="text">Hücrenin metni.</param>
    /// <param name="isDate">
    /// Hücrenin bir dönem yazdığı biliniyor: "11/2026" ve "30.11.2026" da okunur. Bilinmiyorsa yalnız adıyla yazılmış ay sayılır,
    /// günü yazılmış olan ("5 Aralık 2026") basım tarihi olabileceği için sayılmaz.
    /// </param>
    private static IEnumerable<DateOnly> Find(string? text, bool isDate)
    {
        var words = TurkishText.Words(text);
        for (var i = 0; i + 1 < words.Length; i++)
        {
            var followsNumber = i > 0 && IsNumber(words[i - 1]);
            if (Year(words[i + 1]) is { } year && Month(words[i], isDate) is { } month && (isDate || !followsNumber))
            {
                yield return new DateOnly(year, month, 1);
            }
            else if (Year(words[i]) is { } first && Month(words[i + 1], isDate) is { } second && !followsNumber)
            {
                yield return new DateOnly(first, second, 1);
            }
        }
    }

    private static int? Year(string word) => word.Length == 4 && IsNumber(word) && word.StartsWith("20", StringComparison.Ordinal)
        ? int.Parse(word, CultureInfo.InvariantCulture)
        : null;

    private static int? Month(string word, bool allowsNumber) => MonthNames.TryGetValue(word, out var month)
        ? month
        : allowsNumber && word.Length <= 2 && IsNumber(word) && int.Parse(word, CultureInfo.InvariantCulture) is >= 1 and <= 12 and var number
            ? number
            : null;

    private static bool IsNumber(string word) => word.All(char.IsAsciiDigit);
}
