using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Application.Features.Pay;

/// <param name="Law">Bu ay kanundaki değer; kanunda yoksa boş.</param>
/// <param name="Sources">Değerin okunduğu metinler.</param>
public sealed record PayItemDto(PayItem Item, LegalLimit Limit, decimal? Law, IReadOnlyList<PaySourceDto> Sources);

public sealed record PaySourceDto(string Title, string Url);

public sealed record PayRuleValue(PayItem Item, decimal Value);

/// <param name="EffectiveFrom">Geçerli olduğu ilk gün: ayın ilk günü ya da kişinin yeniden işe giriş günü.</param>
/// <param name="Version">Düzeltirken ve silerken geri gönderilir.</param>
/// <param name="IsCurrent">Bu ay geçerli olan kural.</param>
/// <param name="Values">Yalnız yazılan kalemler; öteki kalemler bir üstten gelir.</param>
public sealed record PayRuleDto(DateOnly EffectiveFrom, byte[] Version, bool IsCurrent, IReadOnlyList<PayRuleValue> Values);

/// <param name="Applied">Bu ay geçerli değerler ve kaynakları.</param>
/// <param name="Rules">Firmanın ya da kişinin kendi kuralları, en yenisi önce.</param>
/// <param name="Rehires">Kişinin yeniden işe alınışları, en yenisi önce; önceki dönemin kuralı sonrakinde sayılmaz. Firmada boştur.</param>
public sealed record PayRulesDto(
    IReadOnlyCollection<AppliedRate> Applied, IReadOnlyList<PayRuleDto> Rules, IReadOnlyList<RehireDto> Rehires);

/// <param name="Rehires">Kişinin yeniden işe alınışları, en yenisi önce. Ücret her birinden sonra yeniden yazılır.</param>
/// <param name="Wages">En yenisi önce.</param>
public sealed record WagesDto(IReadOnlyList<RehireDto> Rehires, IReadOnlyList<WageDto> Wages);

/// <param name="EffectiveFrom">Geçerli olduğu ilk gün: ayın ilk günü ya da yeniden işe giriş günü.</param>
/// <param name="Version">Düzeltirken ve silerken geri gönderilir.</param>
/// <param name="IsCurrent">Bu ay geçerli olan ücret. Yeniden işe alınanda önceki dönemin ücreti geçerli değildir.</param>
/// <param name="Amount">Kayıt bu firmanın anahtarlarıyla açılamadıysa boş.</param>
/// <param name="Basis">Ücretin net mi brüt mü kararlaştırıldığı.</param>
public sealed record WageDto(DateOnly EffectiveFrom, byte[] Version, bool IsCurrent, decimal? Amount, WageBasis Basis)
{
    public override string ToString() => nameof(WageDto);
}

/// <summary>Bir personelin bir ayında aylık ücrete eklenen kazançlar. Bordro değildir.</summary>
/// <param name="Periods">Ayda çalışılan her dönem; ay içinde çıkıp yeniden girende ikidir.</param>
public sealed record EmployeePayDto(IReadOnlyList<PeriodPayDto> Periods);

/// <param name="HiredOn">Dönemin başladığı gün.</param>
/// <param name="LeftOn">Dönemin son çalışma günü, bu ayın içindeyse.</param>
/// <param name="Wage">O ay geçerli ücret; yoksa ya da okunamıyorsa boş.</param>
/// <param name="MonthlyHours">Saat ücretinin böleni. Saatle hesaplanan kalem yoksa boş.</param>
/// <param name="Lines">Yalnız o ay karşılığı olan kalemler.</param>
/// <param name="Total">Bir satırın tutarı bulunamadıysa boş.</param>
/// <param name="Notices">Eksikler ve uyarılar.</param>
public sealed record PeriodPayDto(
    DateOnly HiredOn, DateOnly? LeftOn, WageTerms? Wage, AppliedRate? MonthlyHours, IReadOnlyList<PayLine> Lines, decimal? Total,
    IReadOnlyList<PayNotice> Notices)
{
    public override string ToString() => nameof(PeriodPayDto);
}
