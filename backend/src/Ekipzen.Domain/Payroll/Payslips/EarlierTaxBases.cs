using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Domain.Payroll.Payslips;

/// <summary>Önceki ayların istisna matrahının neden güvenle bulunamadığı.</summary>
public enum TaxBaseDoubt
{
    /// <summary>Kişinin dökümde başka satırı da var; yıl içi toplam ikisini de sayıyor olabilir.</summary>
    SeveralRows,

    /// <summary>Bu ayın ya da önceki ayların kanuni tutarı kesinleşmemiş.</summary>
    MonthNotConfirmed,

    /// <summary>İstisnanın bu işyerinde uygulandığı yazılmamış ya da bu ay veya yılın önceki bir ayında uygulanmıyor yazılmış.</summary>
    ExemptionNotApplied,

    /// <summary>Kişi yıl içinde burada daha önce çalışmamış, ama dökümde önceki aylardan matrah var.</summary>
    NotEmployedEarlier,

    /// <summary>Kişi yıl içinde ayrılıp yeniden girmiş; dökümün hangi dönemleri birlikte saydığı bilinmez.</summary>
    Rehired,

    /// <summary>Matrah, çalışılan aylardan biri bütünüyle ücretsiz geçmiş kadar düşük.</summary>
    LooksUnpaid,

    /// <summary>Dökümde kesilen gelir vergisi yok; bulunan matrah sınanamadı.</summary>
    IncomeTaxMissing,

    /// <summary>Dökümde kesilen gelir vergisi, bulunan matrahla çıkmıyor.</summary>
    IncomeTaxDiffers,
}

/// <summary>Müşavirin programının dökümünden, bu aydan önce birikmiş iki matrah.</summary>
/// <param name="TaxBase">Yıl içi matrah ile bu ayınkinin farkı.</param>
/// <param name="Months">Yıl içinde burada, bu aydan önce çalışılan ay sayısı.</param>
/// <param name="MinimumWageTaxBase">O ayların her birinde istisna uygulandıysa birikmiş matrahı; dökümde yoktur. Kanuni tutar yoksa boş.</param>
/// <param name="Doubt">İstisna matrahına güvenilemiyorsa nedeni.</param>
public sealed record EarlierTaxBases(decimal TaxBase, int Months, decimal? MinimumWageTaxBase, TaxBaseDoubt? Doubt)
{
    /// <summary>Yılda burada önceki ay yoktur, dökümde de matrah görünmez.</summary>
    public bool IsEmpty => TaxBase == 0m && Months == 0;

    public override string ToString() => nameof(EarlierTaxBases);
}

/// <summary>Kişinin önceki matrahlarını bulmak için gerekenler.</summary>
public sealed record EarlierTaxBaseSources
{
    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly Month { get; init; }

    /// <summary>Dökümdeki tutarlar.</summary>
    public required IReadOnlyDictionary<StatementLine, decimal> External { get; init; }

    /// <summary>Kişinin dökümde, tutarları burada olmayan başka bir satırı da var.</summary>
    public bool HasOtherRows { get; init; }

    /// <summary>Kişinin bütün çalışma dönemleri, eskiden yeniye.</summary>
    public required IReadOnlyList<EmploymentPeriod> Periods { get; init; }

    /// <summary>Kapanışta donan hali: istisna bu ay bu işyerinde uygulanıyor. Seçilmemişse uygulanmıyor sayılır.</summary>
    public required bool AppliesMinimumWageExemption { get; init; }

    /// <summary>Kişinin tarihli sigorta ve vergi durumları.</summary>
    public required IReadOnlyCollection<EmployeePayrollStatus> Statuses { get; init; }

    public override string ToString() => nameof(EarlierTaxBaseSources);
}

/// <summary>
/// Önceki ayların vergi matrahı dökümde iki sütunun farkıdır. İstisnanın matrahı ise dökümde yoktur; bu işyerinde çalışılan
/// her ay için o ayın asgari ücret matrahı kadar birikir, eksik günde de oranlanmaz (Gelir Vergisi Genel Tebliği 319, m. 6/2,
/// Örnek 7 ve 9). Bulunan matrah dökümde kesilen vergiyi vermiyorsa kullanılmaz.
/// </summary>
public sealed class EarlierTaxBaseReader(StatutoryCalendar calendar)
{
    /// <returns>Dökümde iki matrahtan biri yoksa ya da yıl içi toplam bu ayınkinden küçükse <c>null</c>.</returns>
    public EarlierTaxBases? Read(EarlierTaxBaseSources sources)
    {
        if (Difference(sources.External) is not { } taxBase)
        {
            return null;
        }

        var months = PayrollHistory.WorkedMonths(sources.Periods, sources.Month).ToList();
        var figures = months.Append(sources.Month).Select(calendar.Find).ToList();
        if (figures.Exists(period => period is not { IsConfirmed: true }))
        {
            return new EarlierTaxBases(taxBase, months.Count, null, TaxBaseDoubt.MonthNotConfirmed);
        }

        var exempt = figures.SkipLast(1).Select(period => period!.MinimumWage(WageBasis.Net)).ToList();
        var doubt = FindDoubt(sources, taxBase, months, exempt) ?? CheckIncomeTax(sources.External, taxBase, exempt.Sum(), figures[^1]!);
        return new EarlierTaxBases(taxBase, months.Count, exempt.Sum(), doubt);
    }

    /// <summary>Yıl içi matrahın bu ayınkinden küçük olduğu döküm kendi içinde çelişir.</summary>
    public static bool Contradicts(IReadOnlyDictionary<StatementLine, decimal> external) =>
        external.ContainsKey(StatementLine.TaxBase) && external.ContainsKey(StatementLine.CumulativeTaxBase) && Difference(external) is null;

    private static decimal? Difference(IReadOnlyDictionary<StatementLine, decimal> external) =>
        external.TryGetValue(StatementLine.TaxBase, out var month) && external.TryGetValue(StatementLine.CumulativeTaxBase, out var year)
        && year - month is var before && before >= -ExternalStatementTolerance.PerLine
            ? Math.Max(before, 0m)
            : null;

    private static TaxBaseDoubt? FindDoubt(
        EarlierTaxBaseSources sources, decimal taxBase, List<DateOnly> months, List<decimal> exempt)
    {
        if (sources.HasOtherRows)
        {
            return TaxBaseDoubt.SeveralRows;
        }

        if (months.Count == 0)
        {
            return taxBase > 0m ? TaxBaseDoubt.NotEmployedEarlier : null;
        }

        if (!sources.AppliesMinimumWageExemption || months.Exists(month => IsNotApplied(sources, month)))
        {
            return TaxBaseDoubt.ExemptionNotApplied;
        }

        if (sources.Periods.Count(p => p.Overlaps(new DateOnly(sources.Month.Year, 1, 1), sources.Month.AddMonths(1).AddDays(-1))) > 1)
        {
            return TaxBaseDoubt.Rehired;
        }

        // Bir ayı ücretsiz geçen asgari ücretlinin matrahı öteki ayların toplamı kadardır. Birkaç gün eksiği olan bunun üstünde kalır.
        var oneMonthMissing = exempt.Sum() - exempt.Max() + (ExternalStatementTolerance.PerLine * exempt.Count);
        return taxBase <= oneMonthMissing ? TaxBaseDoubt.LooksUnpaid : null;
    }

    private static bool IsNotApplied(EarlierTaxBaseSources sources, DateOnly month) =>
        sources.Statuses.InForce(sources.Periods, PayTerms.Current(sources.Periods, month), month)?.AppliesMinimumWageExemption == false;

    private static TaxBaseDoubt? CheckIncomeTax(
        IReadOnlyDictionary<StatementLine, decimal> external, decimal taxBase, decimal exemptBase, StatutoryPeriod period)
    {
        if (!external.TryGetValue(StatementLine.IncomeTax, out var withheld))
        {
            return TaxBaseDoubt.IncomeTaxMissing;
        }

        var tariff = period.Tax!.Tariff;
        var tax = Levies.MonthlyTax(tariff, taxBase, external[StatementLine.TaxBase]);
        var exemption = Math.Min(Levies.MonthlyTax(tariff, exemptBase, period.MinimumWage(WageBasis.Net)), tax);
        return ExternalStatementTolerance.Matches(tax - exemption, withheld) ? null : TaxBaseDoubt.IncomeTaxDiffers;
    }
}
