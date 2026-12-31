using Ekipzen.Application.Features.Pay;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>
/// Dosyadaki bir sütunun karşılığı. <see cref="FullName"/> ile sondaki ücret sütunları dışındaki adlar
/// <see cref="EmployeeCard"/> ya da <see cref="PayrollStatusValues"/> alanlarıyla aynıdır; kart kurallarının hatası
/// böylece doğru sütuna yazılır.
/// </summary>
public enum ImportField
{
    FirstName,
    LastName,

    /// <summary>Ad ve soyad tek sütunda. Kişi başka türlü seçmedikçe son kelime soyad sayılır.</summary>
    FullName,
    NationalId,
    BirthDate,
    Gender,
    EducationLevel,
    Phone,
    Email,
    Address,
    EmergencyContactName,
    EmergencyContactPhone,
    HireDate,
    TerminationDate,
    TerminationReason,
    JobTitle,
    Department,
    OccupationCode,
    ContractType,
    WorkType,
    Iban,
    BankName,
    BankBranch,

    /// <summary>Hücrede geçerli bir IBAN varsa <see cref="Iban"/> alanına gider.</summary>
    BankAccountNumber,
    InsuranceNumber,
    Insurance,
    Incentive,
    Disability,
    AppliesMinimumWageExemption,
    Wage,
    WageBasis,

    /// <summary>Aylık, günlük ya da saatlik.</summary>
    WageKind,
    IsMinimumWage,
}
