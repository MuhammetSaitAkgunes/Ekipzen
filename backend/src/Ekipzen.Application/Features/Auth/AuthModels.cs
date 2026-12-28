namespace Ekipzen.Application.Features.Auth;

/// <param name="TwoFactorRequired">
/// İki adımlı giriş bu hesap için şart mı. Şartken <paramref name="TwoFactorEnabled"/> <c>false</c> ise kişi hiçbir kayda
/// ulaşamaz, önce kurulumu yapmalı. Değilse isterse kurar.
/// </param>
public sealed record UserDto(string Id, string Name, string Email, bool TwoFactorEnabled, bool TwoFactorRequired);

/// <summary>Firma ve rol bilerek yoktur: aktif firma adrestedir, rol her istekte erişim kaydından okunur.</summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string RefreshToken,
    UserDto User)
{
    public override string ToString() => nameof(AuthResponse);
}

/// <summary>Doğrulama uygulamasına girilecek anahtar. Bir daha gösterilmez, yenisi üretilir.</summary>
/// <param name="SharedKey">Elle girmek için.</param>
/// <param name="AuthenticatorUri">Kare kod olarak gösterilecek <c>otpauth://</c> adresi.</param>
public sealed record TwoFactorSetup(string SharedKey, string AuthenticatorUri)
{
    public override string ToString() => nameof(TwoFactorSetup);
}
