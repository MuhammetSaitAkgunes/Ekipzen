using Ekipzen.Domain.Garnishments;

namespace Ekipzen.Domain.Payroll;

/// <summary>Bir icra dosyasının bordroya giren hali. Oranı ve tutarı yazıdan gelir; bordro oran önermez ve sınırlamaz.</summary>
public sealed record GarnishmentClaim
{
    public required int GarnishmentId { get; init; }

    public required DeductionType Type { get; init; }

    public required GarnishmentStatus Status { get; init; }

    public required DateOnly ServedOn { get; init; }

    /// <summary>Küçük olan önce gelir. Kapanan dosyada boştur.</summary>
    public int? SortOrder { get; init; }

    public int? RateNumerator { get; init; }

    public int? RateDenominator { get; init; }

    /// <summary>Nafakada süren aylık nafaka, ötekilerde borca sayılan aylık sabit kesinti.</summary>
    public decimal? MonthlyAmount { get; init; }

    /// <summary>Birikmiş borç. Yalnız süren nafakada boştur; nafakada oranla birlikte yazılır, çünkü oran bu borca uygulanır.</summary>
    public decimal? DebtAmount { get; init; }

    /// <summary>Önceki bordrolarda borca sayılan kesintilerin toplamı (<see cref="GarnishmentLine.TowardDebt"/>).</summary>
    public required decimal PaidTowardDebt { get; init; }

    public bool HasRate => RateNumerator is not null && RateDenominator is not null;

    public static GarnishmentClaim From(Garnishment garnishment, decimal paidTowardDebt) => new()
    {
        GarnishmentId = garnishment.Id,
        Type = garnishment.DeductionType,
        Status = garnishment.Status,
        ServedOn = garnishment.ServedOn,
        SortOrder = garnishment.SortOrder,
        RateNumerator = garnishment.RateNumerator,
        RateDenominator = garnishment.RateDenominator,
        MonthlyAmount = garnishment.MonthlyAmount,
        DebtAmount = garnishment.DebtAmount,
        PaidTowardDebt = paidTowardDebt,
    };

    /// <summary>Record'un kendi metni bütün alanları yazar; borç bilgisi günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(GarnishmentClaim);
}

public enum GarnishmentLineState
{
    Deducted,

    /// <summary>Sırada önündeki dosya bitmediği için kesilmedi.</summary>
    Waiting,

    /// <summary>Durdurulduğu için kesilmedi.</summary>
    Suspended,

    /// <summary>Kesilecek borcu kalmamış.</summary>
    PaidOff,
}

/// <param name="CurrentAlimony">Süren aylık nafaka; borçtan düşmez.</param>
/// <param name="TowardDebt">Birikmiş borca sayılan kesinti.</param>
public sealed record GarnishmentLine(
    int GarnishmentId,
    GarnishmentLineState State,
    decimal CurrentAlimony,
    decimal TowardDebt)
{
    public decimal Total => CurrentAlimony + TowardDebt;

    public override string ToString() => nameof(GarnishmentLine);
}
