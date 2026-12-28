using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Bir günden geçerli olan ve sonraki kayda kadar süren sözleşme şartı.</summary>
public interface IPayTerm
{
    /// <summary>
    /// Ayın ilk günü ya da kişinin yeniden işe giriş günü. Bir dönemin ayı bölünmez: bordro onu tek ücretle hesaplar.
    /// </summary>
    DateOnly EffectiveFrom { get; }

    byte[] Version { get; }
}

/// <summary>
/// Firmanın ya da bir personelin kendi hesap değerleri. Yalnız farklı olan kalem yazılır: kişide olmayan firmadan,
/// firmada olmayan kanundan gelir (<see cref="PayRates"/>). Değer değişince eskisi durur, yeni ayla ikincisi eklenir.
/// </summary>
public sealed class PayRule : ITenantScoped, IPayTerm
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Boşsa firmanın kuralıdır.</summary>
    public int? EmployeeId { get; init; }

    public required DateOnly EffectiveFrom { get; init; }

    /// <summary>Yazılan kalemler. Hiç yoksa o aydan itibaren bir üstteki değerlere dönülmüştür.</summary>
    public required IReadOnlyDictionary<PayItem, decimal> Values { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
