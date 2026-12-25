using System.Text;
using System.Text.RegularExpressions;
using FluentValidation;

namespace Ekipzen.Application.Common;

/// <summary>Formdan ya da Excel'den gelen metin, denetlenmeden ve aranmadan önce tek biçime getirilir.</summary>
public static partial class InputText
{
    /// <summary>Kenar ve çift boşluklar gider, boş metin <c>null</c> olur.</summary>
    /// <remarks>
    /// Birleştirme: "ş" bazı dosyalarda iki karakter gelir; aynı görünen ad aramada bulunmazdı. Okunamayan metin
    /// birleştirilemez, olduğu gibi kalır ve <see cref="MustBeReadable{T}"/> kuralında reddedilir.
    /// </remarks>
    public static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = Spaces().Replace(value.Trim(), " ");
        return IsReadable(text) ? text.Normalize() : text;
    }

    /// <summary>Numaralar gruplanarak da yazılır; aradaki boşluklar değerin parçası değildir.</summary>
    public static string? Compact(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Spaces().Replace(value, string.Empty);

    public static IRuleBuilderOptions<T, string?> MustBeReadable<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => value is null || IsReadable(value))
            .WithMessage("'{PropertyName}' okunamayan bir karakter içeriyor. Silip yeniden yazın.");

    /// <summary>Denetim karakteri, yarım kalmış karakter ya da Unicode'da karşılığı olmayan değer yok.</summary>
    public static bool IsReadable(string value) => value.EnumerateRunes().All(rune =>
        !Rune.IsControl(rune) && rune.Value is not (0xFFFD or 0xFFFE or 0xFFFF));

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
