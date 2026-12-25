using System.Text.RegularExpressions;

namespace Ekipzen.Application.Common;

/// <summary>Formdan ya da Excel'den gelen metin, denetlenmeden ve aranmadan önce tek biçime getirilir.</summary>
public static partial class InputText
{
    /// <summary>Kenar ve çift boşluklar gider, boş metin <c>null</c> olur.</summary>
    /// <remarks>Birleştirme: "ş" bazı dosyalarda iki karakter gelir; aynı görünen ad aramada bulunmazdı.</remarks>
    public static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Spaces().Replace(value.Trim(), " ").Normalize();

    /// <summary>Numaralar gruplanarak da yazılır; aradaki boşluklar değerin parçası değildir.</summary>
    public static string? Compact(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Spaces().Replace(value, string.Empty);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
