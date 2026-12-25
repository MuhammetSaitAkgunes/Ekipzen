namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>
/// Dosyadaki bir sütunun karşılığı. <see cref="FullName"/> dışındaki adlar <see cref="EmployeeCard"/>
/// alanlarıyla aynıdır; kart kurallarının hatası böylece doğru sütuna yazılır.
/// </summary>
public enum ImportField
{
    FirstName,
    LastName,

    /// <summary>Ad ve soyad tek sütunda. Son kelime soyad sayılır.</summary>
    FullName,
    NationalId,
    BirthDate,
    EducationLevel,
    Phone,
    Email,
    Address,
    EmergencyContactName,
    EmergencyContactPhone,
    HireDate,
    TerminationDate,
    JobTitle,
    Department,
    OccupationCode,
    ContractType,
    WorkType,
    Iban,
}
