using System.Security.Cryptography;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Pay;

/// <summary>Sigorta ve vergi durumunun şifrelendiği ve açıldığı tek yer.</summary>
public sealed class PayrollStatusMapper(PersonalDataProtector protector, ILogger<PayrollStatusMapper> logger)
{
    private const string Incentive = "PayrollStatus.Incentive";
    private const string Disability = "PayrollStatus.Disability";

    public void Write(PayrollStatusValues values, EmployeePayrollStatus status)
    {
        status.Insurance = values.Insurance;
        status.IncentiveProtected = protector.Protect(values.Incentive, Incentive);
        status.DisabilityProtected = protector.Protect(values.Disability?.ToString(), Disability);
        status.AppliesMinimumWageExemption = values.AppliesMinimumWageExemption;
    }

    /// <returns>Kayıt bu firmanın anahtarlarıyla açılamıyorsa <c>null</c>.</returns>
    public PayrollStatusValues? Read(EmployeePayrollStatus status)
    {
        try
        {
            var disability = protector.Unprotect(status.DisabilityProtected, Disability);
            return new PayrollStatusValues(
                status.Insurance,
                protector.Unprotect(status.IncentiveProtected, Incentive),
                disability is null ? null : Enum.Parse<DisabilityDegree>(disability),
                status.AppliesMinimumWageExemption);
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{EmployeePayrollStatusId} numaralı sigorta ve vergi kaydı bu firmanın anahtarlarıyla açılamadı.", status.Id);
            return null;
        }
    }
}
