using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Application.Features.Pay;

/// <param name="Law">Bu ay kanundaki değer; kanunda yoksa boş.</param>
/// <param name="Sources">Değerin okunduğu metinler.</param>
public sealed record PayItemDto(PayItem Item, LegalLimit Limit, decimal? Law, IReadOnlyList<PaySourceDto> Sources);

public sealed record PaySourceDto(string Title, string Url);

public sealed record PayRuleValue(PayItem Item, decimal Value);

/// <param name="EffectiveFrom">Geçerli olduğu ilk ayın ilk günü; her ayda tek kural vardır.</param>
/// <param name="Version">Düzeltirken ve silerken geri gönderilir.</param>
/// <param name="IsCurrent">Bu ay geçerli olan kural.</param>
/// <param name="Values">Yalnız yazılan kalemler; öteki kalemler bir üstten gelir.</param>
public sealed record PayRuleDto(DateOnly EffectiveFrom, byte[] Version, bool IsCurrent, IReadOnlyList<PayRuleValue> Values);

/// <param name="Applied">Bu ay geçerli değerler ve kaynakları.</param>
/// <param name="Rules">Firmanın ya da kişinin kendi kuralları, en yenisi önce.</param>
/// <param name="ContractStart">Kişinin süren çalışma döneminin ilk ayı; daha eski kuralları bu dönemde sayılmaz.</param>
public sealed record PayRulesDto(
    IReadOnlyCollection<AppliedRate> Applied, IReadOnlyList<PayRuleDto> Rules, DateOnly ContractStart);

/// <param name="EffectiveFrom">Geçerli olduğu ilk ayın ilk günü; her ayda tek ücret vardır.</param>
/// <param name="Version">Düzeltirken ve silerken geri gönderilir.</param>
/// <param name="IsCurrent">Bu ay geçerli olan ücret. Yeniden işe alınanda önceki dönemin ücreti geçerli değildir.</param>
/// <param name="Amount">Kayıt bu firmanın anahtarlarıyla açılamadıysa boş.</param>
/// <param name="Basis">Ücretin net mi brüt mü kararlaştırıldığı.</param>
public sealed record WageDto(DateOnly EffectiveFrom, byte[] Version, bool IsCurrent, decimal? Amount, WageBasis Basis)
{
    public override string ToString() => nameof(WageDto);
}

/// <summary>Bir personelin bir ayında aylık ücrete eklenen kazançlar. Bordro değildir.</summary>
/// <param name="Wage">O ay geçerli ücret; yoksa ya da okunamıyorsa boş.</param>
/// <param name="MonthlyHours">Saat ücretinin böleni. Saatle hesaplanan kalem yoksa boş.</param>
/// <param name="Lines">Yalnız o ay karşılığı olan kalemler.</param>
/// <param name="Total">Bir satırın tutarı bulunamadıysa boş.</param>
/// <param name="Notices">Eksikler ve uyarılar.</param>
public sealed record EmployeePayDto(
    WageTerms? Wage, AppliedRate? MonthlyHours, IReadOnlyList<PayLine> Lines, decimal? Total, IReadOnlyList<PayNotice> Notices)
{
    public override string ToString() => nameof(EmployeePayDto);
}
