using System.Globalization;
using System.Text.RegularExpressions;

namespace Ekipzen.Application.Features.Garnishments;

/// <summary>
/// Ücretten kesilecek pay. Yazılarda hem "1/4" hem "%25" geçer; ikisi de aynı kesre çevrilir ki tek
/// değer iki biçimde saklanmasın.
/// </summary>
public readonly partial record struct DeductionRate(int Numerator, int Denominator)
{
    public static DeductionRate? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var match = Pattern().Match(text);
        if (!match.Success)
        {
            return null;
        }

        return match.Groups["top"].Success
            ? Reduce(Number(match, "top"), Number(match, "bottom"))
            : FromPercent(Number(match, "whole"), match.Groups["decimals"].Value);
    }

    /// <summary>Okunabilen oranın tek biçimi ("1/4"); okunamayan metin, hata gösterilebilsin diye olduğu gibi döner.</summary>
    public static string? Normalize(string? text) => Parse(text)?.ToString() ?? text;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Numerator}/{Denominator}");

    private static DeductionRate? FromPercent(int whole, string decimals) =>
        Reduce((whole * 100) + int.Parse(decimals.PadRight(2, '0'), CultureInfo.InvariantCulture), 10_000);

    /// <returns>Sıfırdan büyük, en çok bütün ücret kadar olan pay; değilse <c>null</c>.</returns>
    private static DeductionRate? Reduce(int numerator, int denominator)
    {
        if (numerator == 0 || numerator > denominator)
        {
            return null;
        }

        var divisor = GreatestCommonDivisor(numerator, denominator);
        return new DeductionRate(numerator / divisor, denominator / divisor);
    }

    private static int GreatestCommonDivisor(int a, int b) => b == 0 ? a : GreatestCommonDivisor(b, a % b);

    private static int Number(Match match, string group) =>
        int.Parse(match.Groups[group].ValueSpan, CultureInfo.InvariantCulture);

    /// <remarks>
    /// Yalın "25" kabul edilmez: 1/25 mi yüzde 25 mi olduğu belli değildir. Payda beş hanelidir: %33,33 kesre
    /// çevrilince 3333/10000 olur ve bu biçimiyle yeniden okunur.
    /// </remarks>
    [GeneratedRegex(@"^\s*(?:(?<top>[0-9]{1,4})\s*/\s*(?<bottom>[0-9]{1,5})|%\s*(?<whole>[0-9]{1,3})(?:[.,](?<decimals>[0-9]{1,2}))?)\s*$")]
    private static partial Regex Pattern();
}
