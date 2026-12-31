using System.Globalization;
using System.Text.RegularExpressions;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Personnel.Occupations;
using Ekipzen.Domain.Common;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <param name="Occupation">Resmî listedeki meslek. Hücre boşsa ya da kod bulunamadıysa boştur.</param>
/// <param name="Notice">Kişiye söylenecek; satırın kaydedilmesini engellemez.</param>
public readonly record struct OccupationReading(NamedCode? Occupation, string? Notice = null);

/// <summary>
/// SGK meslek kodu hücresini okur: kod yalnız ya da önünde, arkasında mesleğin adıyla yazılmış olabilir; Excel onu
/// sayıya ya da tarihe çevirmiş, noktası düşmüş olabilir. Bozulmuş kod ancak resmî listede varsa kabul edilir.
/// </summary>
public static partial class OccupationReader
{
    private const string Unreadable = "Meslek kodu okunamadı, boş bırakıldı. 2411.05 biçiminde yazılmalı.";
    private const string Unlisted = "Bu meslek kodu SGK listesinde bulunamadı, boş bırakıldı. Doğruysa kartından yazın.";

    public static OccupationReading Read(SheetCell cell, OccupationList list)
    {
        var text = AsText(cell);
        if (string.IsNullOrWhiteSpace(text))
        {
            return cell.Kind == CellKind.Empty || cell.Kind == CellKind.Text ? default : new(null, Unreadable);
        }

        var codes = Code().Matches(text).Select(match => $"{match.Groups["group"].Value}.{match.Groups["no"].Value}").Distinct().ToList();
        if (codes.Count != 1 || IdentityNumbers.AppearsIn(text))
        {
            return new(null, Unreadable);
        }

        return list.Find(codes[0]) is { } occupation
            ? new(occupation, NameNotice(Code().Replace(text, " "), occupation.Name))
            : new(null, Unlisted);
    }

    /// <summary>Çizgi ("-") boş hücredir, boş metin döner. Metne çevrilemeyen hücrede <c>null</c>.</summary>
    private static string? AsText(SheetCell cell) => cell.Kind switch
    {
        CellKind.Number when double.IsInteger(cell.Number) && cell.Number is >= 10_000 and < 1_000_000 =>
            cell.Number.ToString("000000", CultureInfo.InvariantCulture),
        CellKind.Number when !double.IsInteger(cell.Number) && Math.Round(cell.Number, 2).Equals(cell.Number) =>
            cell.Number.ToString("0000.00", CultureInfo.InvariantCulture),

        // Türkçe Excel "2411.05" yazısını 2411 yılının mayısı sanabilir.
        CellKind.Date when cell.Date.Day == 1 => cell.Date.ToString("yyyy.MM", CultureInfo.InvariantCulture),
        CellKind.Text => CellReader.Text(cell).Value,
        _ => null,
    };

    /// <summary>Kod esastır. Dosyadaki ad onun başı ya da kısaltılmamış hali değilse söylenir: kod yanlış yazılmış olabilir.</summary>
    private static string? NameNotice(string written, string name)
    {
        var (words, known) = (TurkishText.Words(written), TurkishText.Words(name));
        var shared = Math.Min(words.Length, known.Length);
        return words.Take(shared).SequenceEqual(known.Take(shared))
            ? null
            : $"Meslek adı kodla uyuşmuyor: dosyada \"{string.Join(' ', WordsOf().Matches(written).Select(m => m.Value))}\", SGK listesinde \"{name}\". Koda göre yazılır.";
    }

    /// <summary>Dört ve iki hane; araya nokta ya da virgül konmuş olabilir. Daha uzun bir numaranın parçası değildir.</summary>
    [GeneratedRegex(@"(?<![0-9][.,]?)(?<group>[0-9]{4})[.,]?(?<no>[0-9]{2})(?![.,]?[0-9])")]
    private static partial Regex Code();

    [GeneratedRegex(@"[\p{L}\p{N}][^\s\[\]/|]*")]
    private static partial Regex WordsOf();
}
