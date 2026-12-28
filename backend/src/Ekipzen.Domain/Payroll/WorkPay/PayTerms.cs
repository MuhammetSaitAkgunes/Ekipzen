using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Tarihli kayıtlardan bir ayda geçerli olanı bulur.</summary>
public static class PayTerms
{
    /// <summary>
    /// Kişinin o aydaki sözleşmesinin ilk ayı. Yeniden işe alınan yeni sözleşmeyle çalışır; eski dönemin ücreti yenisine
    /// taşınsaydı yıllar önceki tutarla hesap yapılırdı. Hiç ayrılmamış kişide sınır yoktur.
    /// </summary>
    /// <param name="periods">Kişinin bütün çalışma dönemleri, eskiden yeniye.</param>
    /// <param name="month">Ayın ilk günü.</param>
    public static DateOnly ContractStart(IReadOnlyList<EmploymentPeriod> periods, DateOnly month)
    {
        var current = periods.LastOrDefault(period => period.Start < month.AddMonths(1));
        return current is null || current == periods[0] ? DateOnly.MinValue : new(current.Start.Year, current.Start.Month, 1);
    }

    public static T? InForce<T>(this IEnumerable<T> terms, DateOnly month, DateOnly contractStart)
        where T : class, IPayTerm =>
        terms.Where(term => term.EffectiveFrom >= contractStart && term.EffectiveFrom <= month).MaxBy(term => term.EffectiveFrom);
}
