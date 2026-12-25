using Ekipzen.Application.Common;
using Microsoft.AspNetCore.DataProtection;

namespace Ekipzen.Infrastructure.Personnel;

/// <summary>
/// Kimlik numarası ve IBAN gibi değerleri veritabanına yazılmadan şifreler. Şifre firmaya ve alana
/// bağlıdır: başka bir firmanın ya da başka bir alanın değeri olarak açılmaz.
/// </summary>
public sealed class PersonalDataProtector(IDataProtectionProvider dataProtection, ICurrentTenant tenant)
{
    public string? Protect(string? value, string field) =>
        value is null ? null : Protector(field).Protect(value);

    public string? Unprotect(string? value, string field) =>
        value is null ? null : Protector(field).Unprotect(value);

    private IDataProtector Protector(string field) =>
        dataProtection.CreateProtector("Ekipzen.PersonalData", $"{tenant.Id}", field);
}
