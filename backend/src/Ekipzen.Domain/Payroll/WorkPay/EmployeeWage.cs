using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Personelin aylık ücreti ve geçerli olduğu ilk ay. Zam yeni bir kayıttır; geçmiş ay kendi ücretiyle hesaplanır.</summary>
public sealed class EmployeeWage : ITenantScoped, IPayTerm
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int EmployeeId { get; init; }

    /// <summary>Personelle birlikte eklenirken verilir; numarası henüz yoktur.</summary>
    public Employee? Employee { get; init; }

    public required DateOnly EffectiveFrom { get; init; }

    /// <summary>Tutar açık durmaz.</summary>
    public string AmountProtected { get; set; } = string.Empty;

    public WageBasis Basis { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
