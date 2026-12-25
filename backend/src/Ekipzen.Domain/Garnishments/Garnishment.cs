using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Garnishments;

/// <summary>
/// Bir personelin ücretine gelen haciz yazısının bilgisi. Kesinti burada hesaplanmaz; bordro ileride bu
/// alanları okur. Oranlar mevzuattan değil yazıdan gelir, bu yüzden kodda sabit oran yoktur.
/// </summary>
public sealed class Garnishment : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    public Employee? Employee { get; private set; }

    /// <summary>Formun kendi numarası; aynı gönderim ikinci bir kayıt açamaz.</summary>
    public required Guid CreationRequestId { get; init; }

    /// <summary>Yazıyı gönderen icra dairesi ya da kurum. Dosya numarası yalnız onunla birlikte anlamlıdır.</summary>
    public string Office { get; set; } = string.Empty;

    public string FileNumber { get; set; } = string.Empty;

    public string? Creditor { get; set; }

    /// <summary>
    /// Yazının özlük arşivindeki kaydı; dosya burada saklanmaz. Belge sonradan geri çekilirse bağ kalır, dosya açılmaz.
    /// </summary>
    public int? DocumentId { get; set; }

    /// <summary>Yazının işverene tebliğ edildiği gün.</summary>
    public DateOnly ServedOn { get; set; }

    public DeductionType DeductionType { get; set; }

    /// <summary>Türk lirası. Yalnız nafakada boş olabilir: süren nafakanın toplamı yoktur.</summary>
    public decimal? DebtAmount { get; set; }

    /// <summary>
    /// Ücretten kesilecek pay. Kesir olarak durur: 1/3 yüzdeye çevrilince yuvarlanır ve kesinti kuruş şaşar.
    /// </summary>
    public int? RateNumerator { get; set; }

    public int? RateDenominator { get; set; }

    /// <summary>Oran yerine ya da oranla birlikte, her ay kesilecek sabit tutar (ör. aylık nafaka).</summary>
    public decimal? MonthlyAmount { get; set; }

    public GarnishmentStatus Status { get; set; }

    public DateOnly? ClosedOn { get; set; }

    /// <summary>
    /// Yalnız sıralar: küçük olan önce gelir, aralarında boşluk olabilir. Kapanan dosyada boştur.
    /// </summary>
    public int? SortOrder { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
