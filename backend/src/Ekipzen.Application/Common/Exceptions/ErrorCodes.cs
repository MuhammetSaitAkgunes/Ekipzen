namespace Ekipzen.Application.Common.Exceptions;

/// <summary>Hata yanıtının <c>code</c> alanı. Arayüz ekranı buna göre seçer; metinler değişebilir, bunlar değişmez.</summary>
public static class ErrorCodes
{
    /// <summary>Parola doğru, istek doğrulama koduyla yeniden gönderilmeli.</summary>
    public const string TwoFactorRequired = "two_factor_required";

    /// <summary>Parola doğru, doğrulama kodu kabul edilmedi.</summary>
    public const string TwoFactorInvalid = "two_factor_invalid";

    /// <summary>Oturum var ama iki adımlı giriş kurulmamış.</summary>
    public const string TwoFactorSetupRequired = "two_factor_setup_required";
}
