using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Personnel;

/// <summary>
/// Personelin bitmiş bir çalışma dönemi ve o dönemin iş bilgileri. Süren ya da en son dönem <see cref="Employee"/>
/// satırındadır; kişi yeniden işe alınırken buraya kopyalanır. Sonra yalnız ayrılış nedeni değişir: SGK onu mahkeme kararı
/// ya da arabuluculukla sonradan düzeltebilir.
/// </summary>
public sealed class PastEmployment : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int EmployeeId { get; private set; }

    /// <summary>Yeniden işe alma formunun kendi numarası; aynı gönderim ikinci bir dönem açamaz.</summary>
    public required Guid RehireRequestId { get; init; }

    public required DateOnly HireDate { get; init; }

    public required DateOnly TerminationDate { get; init; }

    /// <summary>Şifresi karttaki gibidir, olduğu gibi kopyalanır.</summary>
    public string? TerminationReasonProtected { get; set; }

    public string? JobTitle { get; init; }

    public string? Department { get; init; }

    public string? OccupationCode { get; init; }

    public ContractType? ContractType { get; init; }

    public WorkType? WorkType { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }
}
