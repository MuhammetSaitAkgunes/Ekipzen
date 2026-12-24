using FluentValidation;

namespace Ekipzen.Application.Features.Auth;

internal static class PasswordInput
{
    /// <summary>Parola özetlenirken işlemci harcanır; üst sınır bunun kötüye kullanılmasını önler.</summary>
    private const int MaxLength = 128;

    /// <summary>Yalnız sınır denetimi. Parola kuralları tek yerde, Identity seçeneklerindedir.</summary>
    public static IRuleBuilderOptions<T, string> IsPasswordInput<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(MaxLength).WithName("Parola");
}
