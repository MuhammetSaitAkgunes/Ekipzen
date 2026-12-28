using System.Globalization;
using System.Text.RegularExpressions;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Common;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <param name="Problem">Hücre bu alanın değeri olarak okunamadıysa nedeni. Hücredeki değeri yinelemez.</param>
public readonly record struct CellReading<T>(T? Value, string? Problem = null)
{
    public static CellReading<T> Failed(string problem) => new(default, problem);
}

/// <summary>
/// Hücreyi kartın alanına çevirir. Yalnız Excel'in biçim bozmalarıyla ilgilenir; değerin geçerli olup
/// olmadığına <see cref="EmployeeCardValidator"/> karar verir. Emin olunamayan değer tahmin edilmez, sorun olur.
/// </summary>
public static partial class CellReader
{
    /// <summary>Excel sayıları en çok 15 hane tutar; daha uzununun son haneleri sıfırlanmıştır.</summary>
    private const double LargestExact = 999_999_999_999_999;

    private const int IbanDigits = 24;

    private const string DateHelp = "Tarih okunamadı. 05.01.2026 biçiminde yazın.";
    private const string ShortYear = "Tarihin yılı dört haneli yazılmalı.";

    private static readonly string[] DateFormats =
        [.. from date in new[] { "d.M.yyyy", "d/M/yyyy", "d-M-yyyy", "yyyy-M-d", "d MMMM yyyy" }
            from time in new[] { "", " H:mm", " H:mm:ss" }
            select date + time];

    private static readonly string[] ShortYearFormats = ["d.M.yy", "d/M/yy", "d-M-yy"];

    public static CellReading<string> Text(SheetCell cell) => cell.Kind switch
    {
        CellKind.Empty => default,
        CellKind.Text => new(IsPlaceholder(cell.Text!) ? null : cell.Text),
        CellKind.Number when Math.Abs(cell.Number) > LargestExact => CellReading<string>.Failed(
            "Excel uzun bir numarayı sayıya çevirmiş, son haneleri kaybolmuş. Hücreyi Metin yapıp numarayı yeniden yazın."),
        CellKind.Number => new(cell.Number.ToString(CultureInfo.InvariantCulture)),
        CellKind.Date => CellReading<string>.Failed("Excel bu hücreyi tarihe çevirmiş. Hücreyi Metin yapıp yeniden yazın."),
        _ => CellReading<string>.Failed("Hücre okunamadı: hata, DOĞRU/YANLIŞ, saat, bozuk karakter ya da çok uzun metin içeriyor."),
    };

    /// <summary>Sayıya dönmüş TC'nin 11 hanesi eksiksizdir; "1,23E+10" yalnız görünüştür.</summary>
    public static CellReading<string> NationalId(SheetCell cell) => Whole(cell) is { } digits ? new(digits) : Text(cell);

    /// <summary>Sayıya dönen telefonun baştaki sıfırı ya da artısı kaybolur.</summary>
    public static CellReading<string> Phone(SheetCell cell) => Whole(cell) switch
    {
        null => Text(cell),
        { Length: 10 } local => new("0" + local),
        { Length: 12 } full when full.StartsWith("90", StringComparison.Ordinal) => new("+" + full),
        var other => new(other),
    };

    public static CellReading<string> Iban(SheetCell cell)
    {
        if (cell.Kind == CellKind.Number)
        {
            return CellReading<string>.Failed(
                "Excel IBAN'ı sayıya çevirmiş, son haneleri kaybolmuş. Hücreyi Metin yapıp IBAN'ı yeniden yazın.");
        }

        var reading = Text(cell);

        // TR'siz yazılan IBAN'a eklenir; yanlış numaraya eklenirse sağlaması tutmaz.
        return InputText.Compact(reading.Value) is { Length: IbanDigits } compact && IdentityNumbers.IsDigits(compact)
            ? new("TR" + compact)
            : reading;
    }

    /// <summary>"2411.50" sayıya dönünce 2411,5 olur, "0110.01" da 110,01. Noktasız olan tamamlanmaz.</summary>
    public static CellReading<string> OccupationCode(SheetCell cell) =>
        cell.Kind == CellKind.Number && !double.IsInteger(cell.Number) && Math.Round(cell.Number, 2).Equals(cell.Number)
            ? new(cell.Number.ToString("0000.00", CultureInfo.InvariantCulture))
            : Text(cell);

    /// <remarks>Tarih biçimi kaybolmuş sayı (46027) çevrilmez: 2026 ya da 5012026 yazan hücreden ayırt edilemez.</remarks>
    public static CellReading<DateOnly?> Date(SheetCell cell) => cell.Kind switch
    {
        CellKind.Empty => default,
        CellKind.Date => new(DateOnly.FromDateTime(cell.Date)),
        CellKind.Text => ParseDate(cell.Text!),
        _ => CellReading<DateOnly?>.Failed("Hücre tarih değil. Excel'de biçimini Tarih yapın ya da 05.01.2026 gibi yazın."),
    };

    /// <param name="cell">Seçenek metin olarak yazılmış hücre.</param>
    /// <param name="choices"><see cref="TurkishText.Key"/> anahtarlarıyla tanınan yazımlar.</param>
    /// <param name="expected">Tanınmayınca kişiye gösterilen seçenekler.</param>
    public static CellReading<T?> Choice<T>(SheetCell cell, IReadOnlyDictionary<string, T> choices, string expected)
        where T : struct
    {
        var text = Text(cell);
        if (text.Value is null)
        {
            return new(null, text.Problem);
        }

        return choices.TryGetValue(TurkishText.Key(Graduate().Replace(text.Value, string.Empty)), out var choice)
            ? new(choice)
            : CellReading<T?>.Failed($"Tanınmadı. Şunlardan biri yazılmalı: {expected}.");
    }

    /// <summary>
    /// Resmî listeden kod. Sayıya dönünce baştaki sıfırları kaybolur ("03" 3 olur). Yanına yalnız kendi adı yazılabilir
    /// ("03 - İstifa"): "25-II" kanunun maddesidir, 25 kodu değil. Yalnız adı yazılmışsa da tahmin edilmez, benzer
    /// nedenlerin sonuçları farklıdır.
    /// </summary>
    /// <param name="cell">Kodun yazıldığı hücre.</param>
    /// <param name="list">Resmî liste.</param>
    /// <param name="expected">Tanınmayınca kişiye gösterilen örnek.</param>
    /// <param name="notes">Kodun yanında adından başka yazılabilenler.</param>
    public static CellReading<string> Code(SheetCell cell, IReadOnlyList<NamedCode> list, string expected, params string[] notes)
    {
        var text = Whole(cell) is { } digits ? new(digits) : Text(cell);
        if (text.Value is null)
        {
            return text;
        }

        var match = CodeAndNote().Match(text.Value);
        var code = match.Groups["code"].Value.PadLeft(list[0].Code.Length, '0');
        return match.Success && list.FirstOrDefault(item => item.Code == code) is { } known
            && IsNoteOf(known, match.Groups["note"].Value, notes)
            ? new(code)
            : CellReading<string>.Failed($"Tanınmadı. {expected}");
    }

    /// <summary>Kodun yanındaki yazı onun adı mı? Adın başı da yeter ("08 emeklilik"), parantez içi de ("03 istifa").</summary>
    private static bool IsNoteOf(NamedCode known, string note, string[] notes)
    {
        var words = TurkishText.Words(note);
        return TurkishText.Words(known.Name).Take(words.Length).SequenceEqual(words)
            || Parenthesized().Matches(known.Name).Select(match => match.Value).Concat(notes)
                .Any(allowed => TurkishText.Words(allowed).SequenceEqual(words));
    }

    private static string? Whole(SheetCell cell) =>
        cell.Kind == CellKind.Number && double.IsInteger(cell.Number) && cell.Number is >= 0 and <= LargestExact
            ? cell.Number.ToString("0", CultureInfo.InvariantCulture)
            : null;

    private static CellReading<DateOnly?> ParseDate(string text)
    {
        var clean = InputText.Clean(text)!;
        if (IsPlaceholder(clean))
        {
            return default;
        }

        if (DateTime.TryParseExact(clean, DateFormats, TurkishText.Culture, DateTimeStyles.None, out var date))
        {
            return new(DateOnly.FromDateTime(date));
        }

        // Yüzyılı tahmin etmek, 1958 doğumluyu 2058 yapabilirdi.
        var shortYear = DateTime.TryParseExact(clean, ShortYearFormats, TurkishText.Culture, DateTimeStyles.None, out _);
        return CellReading<DateOnly?>.Failed(shortYear ? ShortYear : DateHelp);
    }

    /// <summary>Boş bırakmak yerine konan çizgi.</summary>
    private static bool IsPlaceholder(string text) => text.Trim().All(c => c is '-' or '–' or '—');

    [GeneratedRegex(@"^\s*(?<code>[0-9]+)(?<note>.*)$", RegexOptions.Singleline)]
    private static partial Regex CodeAndNote();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parenthesized();

    [GeneratedRegex(@"\s+mezun(u)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Graduate();
}
