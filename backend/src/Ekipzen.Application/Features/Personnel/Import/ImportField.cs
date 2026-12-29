using Ekipzen.Application.Features.Pay;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>
/// Dosyadaki bir sütunun karşılığı. <see cref="FullName"/> dışındaki adlar <see cref="EmployeeCard"/> ya da
/// <see cref="PayrollStatusValues"/> alanlarıyla aynıdır; kart kurallarının hatası böylece doğru sütuna yazılır.
/// </summary>
public enum ImportField
{
    FirstName,
    LastName,

    /// <summary>Ad ve soyad tek sütunda. Son kelime soyad sayılır.</summary>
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
    Insurance,
    Incentive,
    Disability,
    AppliesMinimumWageExemption,
}
