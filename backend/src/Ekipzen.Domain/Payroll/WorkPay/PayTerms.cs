using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Tarihli kayıtlardan bir ayda geçerli olanı bulur.</summary>
public static class PayTerms
{
    /// <summary>O ay süren, yoksa en son dönem. Ayda iki dönem varsa sonrakidir.</summary>
    /// <param name="periods">Kişinin bütün çalışma dönemleri, eskiden yeniye.</param>
    /// <param name="month">Ayın ilk günü.</param>
    public static EmploymentPeriod Current(IReadOnlyList<EmploymentPeriod> periods, DateOnly month) =>
        periods.LastOrDefault(period => period.Start < month.AddMonths(1)) ?? periods[0];

    /// <summary>
    /// Dönemin kayıtlarının başlayabildiği ilk gün. Olağanda giriş ayının başıdır. Kişi aynı ay içinde çıkıp girdiyse o ayın
    /// başı eski dönemindir; yenininki eskisinin son gününden sonra başlar. İlk dönemde sınır yoktur. Eski dönemin kaydı yenisine
    /// taşınmaz: yoksa yıllar önceki ücretle hesap yapılırdı.
    /// </summary>
    /// <param name="periods">Kişinin bütün çalışma dönemleri, eskiden yeniye.</param>
    /// <param name="period">Onlardan biri.</param>
    public static DateOnly TermsFrom(IReadOnlyList<EmploymentPeriod> periods, EmploymentPeriod period)
    {
        if (periods.LastOrDefault(other => other.Start < period.Start) is not { End: { } left })
        {
            return DateOnly.MinValue;
        }

        var month = new DateOnly(period.Start.Year, period.Start.Month, 1);
        return left < month ? month : left.AddDays(1);
    }

    /// <summary>
    /// Dönemin ilk kaydının başladığı gün: giriş ayının başı. Kişi aynı ay içinde çıkıp girdiyse o ayın başı eski
    /// dönemindir, yenininki giriş gününden başlar.
    /// </summary>
    /// <param name="periods">Kişinin bütün çalışma dönemleri, eskiden yeniye.</param>
    /// <param name="period">Onlardan biri.</param>
    public static DateOnly FirstStart(IReadOnlyList<EmploymentPeriod> periods, EmploymentPeriod period) =>
        TermsFrom(periods, period).Day == 1 ? new DateOnly(period.Start.Year, period.Start.Month, 1) : period.Start;

    /// <summary>
    /// Ay başından ya da yeniden işe giriş gününden başlayabilen kayıtlardan, dönemin o ayında geçerli olanı. Bir ayda
    /// kişinin iki dönemi varsa her biri ayrı sorulur: SGK'ya da ayrı bildirilirler.
    /// </summary>
    /// <param name="terms">Kişinin kayıtları.</param>
    /// <param name="periods">Kişinin bütün çalışma dönemleri, eskiden yeniye.</param>
    /// <param name="period">Onlardan, ayda çalışılan biri.</param>
    /// <param name="month">Ayın ilk günü.</param>
    public static T? InForce<T>(
        this IEnumerable<T> terms, IReadOnlyList<EmploymentPeriod> periods, EmploymentPeriod period, DateOnly month)
        where T : class, IPayTerm
    {
        var from = TermsFrom(periods, period);
        var monthEnd = month.AddMonths(1).AddDays(-1);
        var last = period.End < monthEnd ? period.End.Value : monthEnd;
        return terms.Where(term => from <= term.EffectiveFrom && term.EffectiveFrom <= last).MaxBy(term => term.EffectiveFrom);
    }

    /// <summary>Çalışma dönemine bağlı olmayan kayıtlardan ay başında geçerli olanı: firmanın kuralları.</summary>
    public static T? InForce<T>(this IEnumerable<T> terms, DateOnly month)
        where T : class, IPayTerm =>
        terms.Where(term => term.EffectiveFrom <= month).MaxBy(term => term.EffectiveFrom);
}
