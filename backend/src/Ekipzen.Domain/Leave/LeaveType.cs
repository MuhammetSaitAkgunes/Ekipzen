namespace Ekipzen.Domain.Leave;

/// <param name="Code">Yayınlanan kod değişmez; kayıtlarda bu durur.</param>
/// <param name="Name">Ekrandaki adı.</param>
/// <param name="Pay">O günlerin ücretini kim öder.</param>
/// <param name="IsAnnual">Yıllık izin bakiyesinden düşer.</param>
/// <param name="Limits">Kanundaki süre, geçerli olduğu ilk günle birlikte, eskiden yeniye. Kanun süre vermiyorsa boştur.</param>
public sealed record LeaveType(
    string Code, string Name, LeavePay Pay, bool IsAnnual = false, IReadOnlyList<LeaveLimit>? Limits = null)
{
    /// <summary>Bu tarihte başlayan iznin kanundaki süresi, takvim günü olarak.</summary>
    public int? LimitOn(DateOnly start) => Limits?.LastOrDefault(l => l.EffectiveFrom <= start)?.Days;
}

public sealed record LeaveLimit(DateOnly EffectiveFrom, int Days);

public enum LeavePay
{
    Employer,

    /// <summary>Günün ücreti işverenden değil, şartları varsa SGK ödeneğinden gelir.</summary>
    SocialSecurity,

    Unpaid,
}
