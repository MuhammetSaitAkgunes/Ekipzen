using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Infrastructure.Personnel;

/// <summary>
/// Kart ile satır arasındaki tek eşleme; karta alan eklenince iki yöntem de değişir. TC, IBAN, hesap
/// ve SGK sicil numarası ile ayrılış nedeni burada şifrelenir ve açılır.
/// </summary>
public sealed class EmployeeCardMapper(PersonalDataProtector protector)
{
    /// <param name="card">Doğrulanmış kart.</param>
    /// <param name="nationalIdHash">Karttaki TC kimlik numarasının <see cref="NationalIdHasher"/> özeti.</param>
    /// <param name="employee">Yazılacak satır.</param>
    public void Write(EmployeeCard card, byte[]? nationalIdHash, Employee employee)
    {
        employee.FirstName = card.FirstName!;
        employee.LastName = card.LastName!;
        employee.NationalIdProtected = protector.Protect(card.NationalId, nameof(EmployeeCard.NationalId));
        employee.NationalIdHash = nationalIdHash;
        employee.BirthDate = card.BirthDate;
        employee.Gender = card.Gender;
        employee.EducationLevel = card.EducationLevel;
        employee.Phone = card.Phone;
        employee.Email = card.Email;
        employee.Address = card.Address;
        employee.EmergencyContactName = card.EmergencyContactName;
        employee.EmergencyContactPhone = card.EmergencyContactPhone;
        employee.HireDate = card.HireDate!.Value;
        employee.TerminationDate = card.TerminationDate;
        employee.TerminationReasonProtected = ProtectReason(card.TerminationReason);
        employee.JobTitle = card.JobTitle;
        employee.Department = card.Department;
        employee.OccupationCode = card.OccupationCode;
        employee.ContractType = card.ContractType;
        employee.WorkType = card.WorkType;
        employee.IbanProtected = protector.Protect(card.Iban, nameof(EmployeeCard.Iban));
        employee.BankName = card.BankName;
        employee.BankBranch = card.BankBranch;
        employee.BankAccountNumberProtected = protector.Protect(card.BankAccountNumber, nameof(EmployeeCard.BankAccountNumber));
        employee.InsuranceNumberProtected = protector.Protect(card.InsuranceNumber, nameof(EmployeeCard.InsuranceNumber));
    }

    public EmployeeCard Read(Employee employee) => new()
    {
        FirstName = employee.FirstName,
        LastName = employee.LastName,
        NationalId = protector.Unprotect(employee.NationalIdProtected, nameof(EmployeeCard.NationalId)),
        BirthDate = employee.BirthDate,
        Gender = employee.Gender,
        EducationLevel = employee.EducationLevel,
        Phone = employee.Phone,
        Email = employee.Email,
        Address = employee.Address,
        EmergencyContactName = employee.EmergencyContactName,
        EmergencyContactPhone = employee.EmergencyContactPhone,
        HireDate = employee.HireDate,
        TerminationDate = employee.TerminationDate,
        TerminationReason = ReadReason(employee.TerminationReasonProtected),
        JobTitle = employee.JobTitle,
        Department = employee.Department,
        OccupationCode = employee.OccupationCode,
        ContractType = employee.ContractType,
        WorkType = employee.WorkType,
        Iban = protector.Unprotect(employee.IbanProtected, nameof(EmployeeCard.Iban)),
        BankName = employee.BankName,
        BankBranch = employee.BankBranch,
        BankAccountNumber = protector.Unprotect(employee.BankAccountNumberProtected, nameof(EmployeeCard.BankAccountNumber)),
        InsuranceNumber = protector.Unprotect(employee.InsuranceNumberProtected, nameof(EmployeeCard.InsuranceNumber)),
    };

    public void WriteReason(string? reason, PastEmployment employment) =>
        employment.TerminationReasonProtected = ProtectReason(reason);

    /// <summary>Kartın ya da biten dönemin ayrılış nedeni; ötekiler açılmadan okunur.</summary>
    public string? ReadReason(string? reasonProtected) =>
        protector.Unprotect(reasonProtected, nameof(EmployeeCard.TerminationReason));

    private string? ProtectReason(string? reason) => protector.Protect(reason, nameof(EmployeeCard.TerminationReason));

    public PastEmploymentDto Read(PastEmployment employment) => new(
        employment.Id,
        employment.HireDate,
        employment.TerminationDate,
        ReadReason(employment.TerminationReasonProtected),
        employment.JobTitle,
        employment.Department,
        employment.OccupationCode,
        employment.ContractType,
        employment.WorkType);
}
