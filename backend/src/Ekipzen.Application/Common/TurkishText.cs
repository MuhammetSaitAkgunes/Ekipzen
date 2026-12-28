using System.Globalization;
using System.Text;

namespace Ekipzen.Application.Common;

/// <summary>Kişilerin elle yazdığı metinlerin karşılaştırılması. Arama ve sıralama veritabanının işidir.</summary>
public static class TurkishText
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Büyük küçük harf ayrımı olmadan aynı metin; "IŞIK" ile "ışık" eştir, "Işıl" ile "İşil" değildir.</summary>
    public static string Lower(string? value) => InputText.Clean(value)?.ToLower(Culture) ?? string.Empty;

    /// <summary>
    /// Yazım farklarını yok sayan anahtar: "T.C. KİMLİK NO", "TC Kimlik No" ve "tc kimlik no" aynıdır,
    /// Türkçe harfsiz yazılan "ISE GIRIS" ile "İşe Giriş" de.
    /// </summary>
    public static string Key(string? value) => string.Concat(Words(value));

    /// <summary>Aynı anahtarın kelimeleri. "25-I" ile "25 i" aynıdır, "25 işveren" ile "25 işverenin" değildir.</summary>
    public static string[] Words(string? value)
    {
        var words = new StringBuilder();
        foreach (var c in Lower(value).Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
            {
                words.Append(c == 'ı' ? 'i' : c);
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                words.Append(' ');
            }
        }

        return words.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
