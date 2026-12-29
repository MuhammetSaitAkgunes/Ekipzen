namespace Ekipzen.Domain.Reminders;

/// <summary>WhatsApp bağlantısının istediği biçim: ülke koduyla başlayan, yalnız rakam olan numara.</summary>
public static class WhatsAppNumber
{
    public const int MaximumLength = 15;

    private const int MinimumLength = 8;
    private const int NationalLength = 10;
    private const string Turkey = "90";

    /// <summary>Numaraların yazılırken konulan ayraçları.</summary>
    private const string Separators = " ()-./";

    /// <summary>
    /// Türkiye numarası her yazılışıyla kabul edilir (0532…, 532…, 90532…, +90 532…). Başka ülkeninki "+" ya da "00" ile
    /// başlamalı: ülke kodu tahmin edilirse ileti yabancı birine gider.
    /// </summary>
    /// <returns>Emin olunamayan yazılışta <c>null</c>.</returns>
    public static string? Normalize(string? value)
    {
        var text = string.Concat((value ?? string.Empty).Where(c => !Separators.Contains(c)));
        var international = text.StartsWith('+') ? text[1..] : text.StartsWith("00", StringComparison.Ordinal) ? text[2..] : null;
        var digits = international ?? text;
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }

        return international is not null && !international.StartsWith(Turkey, StringComparison.Ordinal)
            ? Foreign(international)
            : Turkish(digits);
    }

    private static string? Foreign(string digits) =>
        digits[0] != '0' && digits.Length is >= MinimumLength and <= MaximumLength ? digits : null;

    private static string? Turkish(string digits)
    {
        var national = digits.Length switch
        {
            NationalLength => digits,
            NationalLength + 1 when digits[0] == '0' => digits[1..],
            NationalLength + 2 when digits.StartsWith(Turkey, StringComparison.Ordinal) => digits[2..],
            _ => null,
        };

        // Alan kodları 2, 3 ve 4 ile, cep numaraları 5 ile başlar.
        return national?[0] is >= '2' and <= '5' ? Turkey + national : null;
    }
}
