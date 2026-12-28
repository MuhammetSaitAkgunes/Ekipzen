using System.Globalization;
using System.Security.Cryptography;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Pay;

/// <summary>Ücretin şifrelendiği ve açıldığı tek yer.</summary>
public sealed class WageMapper(PersonalDataProtector protector, ILogger<WageMapper> logger)
{
    private const string Amount = "Wage.Amount";

    public string Protect(decimal amount) => protector.Protect(amount.ToString(CultureInfo.InvariantCulture), Amount)!;

    /// <returns>Kayıt bu firmanın anahtarlarıyla açılamıyorsa <c>null</c>.</returns>
    public WageTerms? Read(EmployeeWage wage)
    {
        try
        {
            return new WageTerms(
                decimal.Parse(protector.Unprotect(wage.AmountProtected, Amount)!, CultureInfo.InvariantCulture), wage.Basis);
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{EmployeeWageId} numaralı ücret kaydı bu firmanın anahtarlarıyla açılamadı.", wage.Id);
            return null;
        }
    }
}
