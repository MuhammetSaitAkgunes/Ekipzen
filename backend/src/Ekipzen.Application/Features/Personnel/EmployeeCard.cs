using Ekipzen.Application.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Application.Features.Personnel;

/// <summary>
/// Personel kartının alanları; ekleme, düzeltme ve okumada aynıdır. Metinler atanırken tek biçime
/// getirilir, bu yüzden iki kart alan alan karşılaştırılabilir.
/// </summary>
public sealed record EmployeeCard
{
    public string? FirstName { get; init => field = InputText.Clean(value); }

    public string? LastName { get; init => field = InputText.Clean(value); }

    /// <summary>TC ya da yabancı kimlik numarası.</summary>
    public string? NationalId { get; init => field = InputText.Compact(value); }

    public DateOnly? BirthDate { get; init; }

    public Gender? Gender { get; init; }

    public EducationLevel? EducationLevel { get; init; }

    public string? Phone { get; init => field = InputText.Clean(value); }

    public string? Email { get; init => field = InputText.Clean(value); }

    public string? Address { get; init => field = InputText.Clean(value); }

    public string? EmergencyContactName { get; init => field = InputText.Clean(value); }

    public string? EmergencyContactPhone { get; init => field = InputText.Clean(value); }

    public DateOnly? HireDate { get; init; }

    /// <summary>Son çalışma günü. Boşsa personel çalışıyordur.</summary>
    public DateOnly? TerminationDate { get; init; }

    /// <summary>SGK'nın ayrılış nedeni kodu (<see cref="TerminationReasons"/>).</summary>
    public string? TerminationReason { get; init => field = InputText.Compact(value); }

    public string? JobTitle { get; init => field = InputText.Clean(value); }

    public string? Department { get; init => field = InputText.Clean(value); }

    /// <summary>SGK meslek kodu.</summary>
    public string? OccupationCode { get; init => field = InputText.Compact(value); }

    public ContractType? ContractType { get; init; }

    public WorkType? WorkType { get; init; }

    public string? Iban { get; init => field = InputText.Compact(value)?.ToUpperInvariant(); }

    public string? BankName { get; init => field = InputText.Clean(value); }

    /// <summary>Şubenin kodu ya da adı.</summary>
    public string? BankBranch { get; init => field = InputText.Clean(value); }

    /// <summary>IBAN'ı bilinmeyen hesabın numarası.</summary>
    public string? BankAccountNumber { get; init => field = InputText.Compact(value); }

    /// <summary>SGK sicil numarası. TC kimlik numarası bunun yerine de kullanılır.</summary>
    public string? InsuranceNumber { get; init => field = InputText.Compact(value); }

    /// <summary>Record'un kendi metni bütün alanları yazar; kart bir günlüğe düşerse TC ve IBAN da düşerdi.</summary>
    public override string ToString() => nameof(EmployeeCard);
}
