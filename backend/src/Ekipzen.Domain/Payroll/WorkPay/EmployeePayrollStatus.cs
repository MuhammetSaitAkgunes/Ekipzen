using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Kişinin 5510 sayılı Kanun'daki sigortalılığı. Adı veritabanında durur, değişmez.</summary>
public enum InsuranceStatus
{
    /// <summary>Hizmet akdiyle çalışan, bütün sigorta kollarına tabi (md. 4/1-a).</summary>
    FullCoverage,

    /// <summary>Emekli olup sosyal güvenlik destek primiyle çalışan (md. 30, geçici md. 14).</summary>
    SupportPremium,

    /// <summary>Aday çırak, çırak, stajyer ve kursiyer (md. 5).</summary>
    ApprenticeOrIntern,

    /// <summary>Bunların dışındaki bir sigortalılık.</summary>
    Other,
}

/// <summary>
/// Personelin sigorta ve vergi durumu ve geçerli olduğu ilk ay. Teşvik biter, kişi emekli olur: durum değişince yeni ay
/// eklenir. Karta yazılsaydı, ocağın başında yapılan değişiklik henüz kapanmamış aralığı da değiştirirdi. Ay içinde çıkıp
/// yeniden giren kişinin yeni dönemi o ayın ortasında, giriş gününden başlar.
/// </summary>
public sealed class EmployeePayrollStatus : ITenantScoped, IPayTerm
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int EmployeeId { get; init; }

    /// <summary>Personelle birlikte eklenirken verilir; numarası henüz yoktur.</summary>
    public Employee? Employee { get; init; }

    public required DateOnly EffectiveFrom { get; init; }

    public InsuranceStatus? Insurance { get; set; }

    /// <summary>Teşvikin kanun numarası (<see cref="InsuranceIncentives"/>).</summary>
    public string? IncentiveProtected { get; set; }

    /// <summary>Vergi indiriminin engellilik derecesi (<see cref="DisabilityDegree"/>).</summary>
    public string? DisabilityProtected { get; set; }

    /// <summary>Asgari ücretin vergi istisnası bu işverende mi uygulanıyor.</summary>
    public bool? AppliesMinimumWageExemption { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
