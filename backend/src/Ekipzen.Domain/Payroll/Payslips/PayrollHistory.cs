using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Payroll.Payslips;

/// <param name="PayrollId">Yürürlükteki onaylı bordro.</param>
/// <param name="Payslip">Kişinin o bordrodaki donmuş kaydı.</param>
public sealed record EarlierPayslip(int PayrollId, Payslip Payslip)
{
    public override string ToString() => nameof(EarlierPayslip);
}

/// <summary>Bir aya önceki aylardan devreden vergi matrahları.</summary>
public sealed record BroughtForward(decimal TaxBase, decimal MinimumWageTaxBase, TaxBaseSource Source, int? PayrollId = null)
{
    public override string ToString() => nameof(BroughtForward);
}

/// <summary>
/// Kişinin bordrosunun önceki aylardan okuduğu her şey: yıl içi vergi matrahı, icra borcuna sayılanlar, prim tavanından
/// devreden. Aylar sırayla kapanmayabilir ve onaylı bir bordro sonradan düşebilir; bu yüzden eksik ay sıfır sayılmaz,
/// hangi ayın eksik olduğu söylenir.
/// </summary>
/// <param name="periods">Kişinin bütün çalışma dönemleri.</param>
/// <param name="earlier">Önceki ayların yürürlükteki onaylı bordroları; en az son iki ay, yılın önceki ayları ve icrası olanda bütün aylar.</param>
/// <param name="entries">Kişinin ay ay elle yazılmış girdileri.</param>
public sealed class PayrollHistory(
    IReadOnlyList<EmploymentPeriod> periods, IReadOnlyCollection<EarlierPayslip> earlier,
    IReadOnlyDictionary<DateOnly, MonthlyPayValues> entries)
{
    /// <summary>5510 sayılı Kanun md. 80: tavanı aşan ek ödeme en çok sonraki iki aya devreder.</summary>
    public const int PremiumCarryMonths = 2;

    private readonly ILookup<DateOnly, EarlierPayslip> _byMonth = earlier.ToLookup(e => e.Payslip.Month);

    /// <summary>Yılın bu aydan önce çalışılan ayları.</summary>
    public static IEnumerable<DateOnly> WorkedMonths(IReadOnlyList<EmploymentPeriod> periods, DateOnly month) =>
        MonthsBetween(new DateOnly(month.Year, 1, 1), month).Where(m => Worked(periods, m));

    /// <summary>Yılın bu aydan önce çalışılan son ayı; matrah ondan devreder.</summary>
    public static DateOnly? LastWorkedMonth(IReadOnlyList<EmploymentPeriod> periods, DateOnly month) =>
        WorkedMonths(periods, month).Select(m => (DateOnly?)m).LastOrDefault();

    /// <param name="month">Bordronun ayı.</param>
    /// <param name="missing">Matrah bulunamadıysa bordrosu eksik olan ay.</param>
    /// <returns>Matrah bulunamadıysa <c>null</c>.</returns>
    public BroughtForward? FindTaxBases(DateOnly month, out DateOnly? missing)
    {
        missing = null;
        var last = LastWorkedMonth(periods, month);
        if (last is { } previous && FindCalculated(previous) is { } payslip)
        {
            return new BroughtForward(
                payslip.Payslip.Statement!.CumulativeTaxBase, payslip.Payslip.Statement.CumulativeMinimumWageTaxBase,
                TaxBaseSource.EarlierPayroll, payslip.PayrollId);
        }

        if (entries.GetValueOrDefault(month) is { HasTaxBases: true } entered)
        {
            return new BroughtForward(
                entered.TaxBaseBefore!.Value, entered.MinimumWageTaxBaseBefore!.Value,
                entered.TaxBasesFromStatement ? TaxBaseSource.ExternalStatement : TaxBaseSource.Entered);
        }

        missing = last;
        return last is null
            ? new BroughtForward(0m, 0m, month.Month == 1 ? TaxBaseSource.YearStart : TaxBaseSource.StartedHere)
            : null;
    }

    /// <summary>
    /// Kullanılan matrah önceki ayların bugünkü haline uymuyor mu? Üç yoldan olur: matrahın alındığı bordro düşmüştür, elle
    /// yazılmış matrahın ayı sonradan başka bir toplamla onaylanmıştır ya da önceki ayın kendi matrahı uymuyordur.
    /// </summary>
    public bool AreOutdated(DateOnly month, BroughtForward used) =>
        LastWorkedMonth(periods, month) is { } previous
        && (FindCalculated(previous)?.Payslip is { } current
            ? !IsSame(used, current.Statement!) || HasOutdatedTaxBases(current)
            : used.Source == TaxBaseSource.EarlierPayroll);

    /// <summary>Onaylı bordronun matrahı ya da icraya önce kesilen toplamı bugün başka çıkardı ya da artık bulunamıyor.</summary>
    /// <param name="payslip">Kişinin onaylı bordrosu. Hesaplanamamışsa uymayan bir şeyi yoktur.</param>
    public bool HasOutdatedBases(Payslip payslip) => HasOutdatedTaxBases(payslip) || HasOutdatedDebt(payslip);

    private bool HasOutdatedDebt(Payslip payslip) => payslip.Input is { } input && input.Garnishments
        .Where(claim => claim is { Status: GarnishmentStatus.Open, DebtAmount: not null })
        .Any(claim => FindPaidDebt(claim.GarnishmentId, claim.ServedOn, payslip.Month, out _) is not { } paid
            || !ExternalStatementTolerance.Matches(claim.PaidTowardDebt, paid));

    private bool HasOutdatedTaxBases(Payslip payslip) =>
        payslip is { Input: { } input, TaxBasesFrom: { } source }
        && AreOutdated(payslip.Month, new BroughtForward(input.TaxBaseBefore, input.MinimumWageTaxBaseBefore, source));

    private static bool IsSame(BroughtForward used, PayrollStatement current) =>
        ExternalStatementTolerance.Matches(used.TaxBase, current.CumulativeTaxBase)
        && ExternalStatementTolerance.Matches(used.MinimumWageTaxBase, current.CumulativeMinimumWageTaxBase);

    /// <summary>Dosyanın borcuna bu aydan önce sayılan toplam.</summary>
    /// <param name="garnishmentId">İcra kaydı.</param>
    /// <param name="servedOn">Tebliğ günü; ondan önceki aylarda kesinti olamaz.</param>
    /// <param name="month">Bordronun ayı.</param>
    /// <param name="missing">Toplam bulunamadıysa bordrosu eksik olan ilk ay.</param>
    /// <returns>Aradaki bir ayın kesintisi bilinmiyorsa <c>null</c>.</returns>
    public decimal? FindPaidDebt(int garnishmentId, DateOnly servedOn, DateOnly month, out DateOnly? missing)
    {
        var (from, paid) = entries
            .Where(e => e.Key <= month)
            .OrderByDescending(e => e.Key)
            .SelectMany(e => e.Value.PaidDebts.Where(p => p.GarnishmentId == garnishmentId).Select(p => (e.Key, p.Amount)))
            .FirstOrDefault((new DateOnly(servedOn.Year, servedOn.Month, 1), 0m));
        missing = null;
        foreach (var earlierMonth in MonthsBetween(from, month).Where(m => Worked(periods, m)))
        {
            if (FindCalculated(earlierMonth)?.Payslip.Statement!.Garnishments.FirstOrDefault(l => l.GarnishmentId == garnishmentId) is not { } line)
            {
                missing = earlierMonth;
                return null;
            }

            paid += line.TowardDebt;
        }

        return paid;
    }

    /// <summary>Önceki iki aydan birinde tavanı aşan ek ödeme var; aşan kısım bu ayın primine de girerdi.</summary>
    public bool CarriesPremium(DateOnly month) => MonthsBetween(month.AddMonths(-PremiumCarryMonths), month).Any(ExceedsCeiling);

    /// <summary>
    /// Önceki iki aydan birine ek ödeme yazılmış, ama o ayın onaylı bir hesabı yok: tavanı aşıp aşmadığı bilinmiyor.
    /// </summary>
    public bool MayCarryPremium(DateOnly month) => MonthsBetween(month.AddMonths(-PremiumCarryMonths), month).Any(m =>
        entries.GetValueOrDefault(m) is { HasExtraPayment: true } && FindCalculated(m) is null && !ExceedsCeiling(m));

    private bool ExceedsCeiling(DateOnly month) =>
        _byMonth[month].Any(e => e.Payslip.Refusals.Any(r => r.Reason == RefusalReason.PremiumCeilingExceeded));

    private EarlierPayslip? FindCalculated(DateOnly month) => _byMonth[month].FirstOrDefault(e => e.Payslip.Statement is not null);

    private static bool Worked(IReadOnlyList<EmploymentPeriod> periods, DateOnly month) =>
        periods.Any(p => p.Overlaps(month, month.AddMonths(1).AddDays(-1)));

    private static IEnumerable<DateOnly> MonthsBetween(DateOnly first, DateOnly end)
    {
        for (var month = first; month < end; month = month.AddMonths(1))
        {
            yield return month;
        }
    }
}
