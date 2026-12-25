using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Personnel;

/// <summary>
/// Firmanın bir personeli. İşten ayrılan silinmez, <see cref="TerminationDate"/> yazılır. TC kimlik
/// numarası ve IBAN burada açık durmaz: yalnız şifreli hali ve numaranın anahtarlı özeti vardır.
/// </summary>
public sealed class Employee : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Formun ya da aktarılan satırın kendi numarası; aynı gönderim ikinci bir personel açamaz.</summary>
    public required Guid CreationRequestId { get; init; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? NationalIdProtected { get; set; }

    /// <summary>Numaranın tamamıyla arama ve mükerrer denetimi için. Anahtarı firmaya özeldir.</summary>
    public byte[]? NationalIdHash { get; set; }

    public DateOnly? BirthDate { get; set; }

    public EducationLevel? EducationLevel { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public string? Address { get; set; }

    public string? EmergencyContactName { get; set; }

    public string? EmergencyContactPhone { get; set; }

    public DateOnly HireDate { get; set; }

    /// <summary>Son çalışma günü. Boşsa personel çalışıyordur.</summary>
    public DateOnly? TerminationDate { get; set; }

    public string? JobTitle { get; set; }

    public string? Department { get; set; }

    /// <summary>SGK meslek kodu.</summary>
    public string? OccupationCode { get; set; }

    public ContractType? ContractType { get; set; }

    public WorkType? WorkType { get; set; }

    public string? IbanProtected { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
