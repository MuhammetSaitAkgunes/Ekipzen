using Microsoft.AspNetCore.Identity;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>Kullanıcıya ulaşabilen Identity mesajlarının Türkçesi.</summary>
public sealed class TurkishIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError ConcurrencyFailure() =>
        Error(nameof(ConcurrencyFailure), "Kayıt bu sırada değişti, yeniden deneyin.");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"Parola en az {length} karakter olmalı.");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "Parolada en az bir rakam olmalı.");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "Parolada en az bir küçük harf (a-z) olmalı.");

    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), "Parolada en az bir büyük harf (A-Z) olmalı.");

    private static IdentityError Error(string code, string description) =>
        new() { Code = code, Description = description };
}
