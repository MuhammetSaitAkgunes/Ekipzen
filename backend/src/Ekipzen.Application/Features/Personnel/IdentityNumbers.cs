using System.Text.RegularExpressions;

namespace Ekipzen.Application.Features.Personnel;

/// <summary>TC kimlik numarası ve IBAN'ın kendi sağlama kuralları; bir hanesi yanlış yazılanı yakalar.</summary>
public static partial class IdentityNumbers
{
    public const int NationalIdLength = 11;

    private const int IbanLength = 26;

    public static bool IsDigits(string value) => value.All(char.IsAsciiDigit);

    /// <remarks>99 ile başlayan yabancı kimlik numaraları da aynı kurala uyar.</remarks>
    public static bool IsNationalId(string value)
    {
        if (value.Length != NationalIdLength || !IsDigits(value) || value[0] == '0')
        {
            return false;
        }

        var digits = value.Select(c => c - '0').ToArray();
        var odd = digits[0] + digits[2] + digits[4] + digits[6] + digits[8];
        var even = digits[1] + digits[3] + digits[5] + digits[7];
        return digits[9] == ((odd * 7) + (even * 9)) % 10
            && digits[10] == digits[..10].Sum() % 10;
    }

    /// <summary>Türkiye IBAN'ı: "TR" ve 24 rakam, 97'ye bölümünden kalan 1.</summary>
    public static bool IsTurkishIban(string value)
    {
        if (value.Length != IbanLength || !value.StartsWith("TR", StringComparison.Ordinal) || !IsDigits(value[2..]))
        {
            return false;
        }

        // Ülke kodu ve sağlama sona alınır; T = 29, R = 27.
        var remainder = 0;
        foreach (var digit in value[4..] + "2927" + value[2..4])
        {
            remainder = ((remainder * 10) + (digit - '0')) % 97;
        }

        return remainder == 1;
    }

    /// <summary>Metnin içinde, bitişik ya da gruplanarak yazılmış geçerli bir TC ya da (TR'si olmasa da) IBAN var.</summary>
    /// <remarks>Artıyla başlayan rakamlar yabancı bir telefondur; 11 haneli olanı rastlantıyla TC'ye benzeyebilirdi.</remarks>
    public static bool AppearsIn(string text) =>
        NumberGroups().Matches(text).Where(group => group.Value[0] != '+').Any(group =>
            IsIdentity(string.Concat(group.Value.Where(char.IsAsciiDigit)))
            || DigitRuns().Matches(group.Value).Any(run => IsIdentity(run.Value)));

    private static bool IsIdentity(string digits) => IsNationalId(digits) || IsTurkishIban("TR" + digits);

    [GeneratedRegex(@"\+?[0-9]+(?:[ .-][0-9]+)*")]
    private static partial Regex NumberGroups();

    [GeneratedRegex("[0-9]+")]
    private static partial Regex DigitRuns();
}
