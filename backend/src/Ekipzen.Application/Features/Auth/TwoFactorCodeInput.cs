using FluentValidation;

namespace Ekipzen.Application.Features.Auth;

internal static class TwoFactorCodeInput
{
    /// <summary>
    /// Tam altı ASCII rakam. Identity kodu sayıya çevirip karşılaştırır; boşluklu ya da artı işaretli
    /// bir yazım, kullanılmış kodu başka bir kodmuş gibi gösterirdi.
    /// </summary>
    public static IRuleBuilderOptions<T, string?> IsTwoFactorCode<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Matches(@"\A[0-9]{6}\z").WithMessage("Doğrulama kodu altı rakam olmalı.");
}
