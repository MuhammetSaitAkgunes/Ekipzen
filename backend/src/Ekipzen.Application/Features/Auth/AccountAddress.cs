using FluentValidation;

namespace Ekipzen.Application.Features.Auth;

internal static class AccountAddress
{
    private const string Separators = "<>\"(),;:";

    /// <summary>Hesap açılacak adres: yalnız görünür ASCII karakter, ayraç yok.</summary>
    /// <remarks>Yalnız hesap açan isteklerde aranır; var olan hesabın girişi bu kurala bağlı değildir.</remarks>
    public static IRuleBuilderOptions<T, string?> IsAccountAddress<T>(this IRuleBuilder<T, string?> rule) => rule
        .NotEmpty()
        .EmailAddress()
        .MaximumLength(256)
        .Must(address => address is null || address.Trim().All(IsAllowed))
        .WithMessage("E-posta adresinde Türkçe harf, boşluk ya da ayraç (virgül, noktalı virgül, parantez gibi) olamaz.");

    private static bool IsAllowed(char c) => c is > ' ' and < '\u007F' && !Separators.Contains(c);
}
