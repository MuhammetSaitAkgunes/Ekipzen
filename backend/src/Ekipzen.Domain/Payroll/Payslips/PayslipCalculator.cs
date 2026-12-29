using System.Globalization;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Domain.Payroll.Payslips;

/// <summary>Bir kişinin bir ayının bordrosuna giren her şey. Canlı puantaj ve ücret burada yoktur: ay kapanışta dondu.</summary>
public sealed record PayslipSources
{
    public required ClosedEmployment Employment { get; init; }

    /// <summary>Kişi bu ay çıkıp yeniden girmiş; ayda iki dönemi var.</summary>
    public required bool IsSplitMonth { get; init; }

    /// <summary>Firmanın o ay geçerli bordro ayarı; hiç yazılmamışsa boş.</summary>
    public required PayrollSettings? Settings { get; init; }

    public required MonthlyPayValues Entered { get; init; }

    public required PayrollHistory History { get; init; }

    /// <summary>Kişinin bugünkü icra kayıtları. Kapanışta donmazlar: yazı ay kapandıktan sonra da gelir.</summary>
    public required IReadOnlyList<Garnishment> Garnishments { get; init; }

    public required IReadOnlyDictionary<StatementLine, decimal> External { get; init; }

    public override string ToString() => nameof(PayslipSources);
}

/// <summary>
/// Kapanmış aydan bordro çıkarır. Eksik bilgi varsayılmaz: hesaplanamayan kişi bütün nedenleriyle döner.
/// </summary>
public sealed class PayslipCalculator(PayrollCalculator calculator)
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    public Payslip Calculate(PayslipSources sources)
    {
        var month = sources.Employment.Month;
        var bases = sources.History.FindTaxBases(month, out var missingMonth);
        var claims = ReadClaims(sources, out var missingDebtMonth);
        IReadOnlyList<PayrollRefusal> refusals = calculator.RefuseMonth(month) is { } unsupported
            ? [unsupported]
            : [.. Unsupported(sources), .. Missing(sources), .. MissingMonths(missingMonth, missingDebtMonth)];
        var input = refusals.Count == 0 ? ToInput(sources, bases!, claims) : null;
        var outcome = input is null ? null : calculator.Calculate(input);
        return new Payslip
        {
            EmployeeId = sources.Employment.EmployeeId,
            Month = month,
            HiredOn = sources.Employment.HiredOn,
            LeftOn = sources.Employment.LeftOn,
            Input = input,
            Statement = outcome?.Statement,
            Refusals = outcome?.Refusals ?? refusals,
            Notices = [.. FindNotices(sources, bases)],
            TaxBasesFrom = bases?.Source,
            TaxBasesPayrollId = bases?.PayrollId,
            External = sources.External,
        };
    }

    /// <summary>O ay tebliğ edilmiş ve kapanmamış dosyalar.</summary>
    public static bool Concerns(Garnishment garnishment, DateOnly month) =>
        garnishment.Status != GarnishmentStatus.Closed && garnishment.ServedOn < month.AddMonths(1);

    /// <summary>Kesintisi borçtan düşen dosyanın bugüne kadar ne kadar ödendiği bilinmeli; süren nafakanın borcu yoktur.</summary>
    public static bool NeedsPaidDebt(Garnishment garnishment) =>
        garnishment is { Status: GarnishmentStatus.Open, DebtAmount: not null };

    private static List<GarnishmentClaim> ReadClaims(PayslipSources sources, out DateOnly? missingMonth)
    {
        missingMonth = null;
        var month = sources.Employment.Month;
        var claims = new List<GarnishmentClaim>();
        foreach (var garnishment in sources.Garnishments.Where(g => Concerns(g, month)))
        {
            var paid = 0m;
            if (NeedsPaidDebt(garnishment))
            {
                paid = sources.History.FindPaidDebt(garnishment.Id, garnishment.ServedOn, month, out var missing) ?? 0m;
                missingMonth ??= missing;
            }

            claims.Add(GarnishmentClaim.From(garnishment, paid));
        }

        return claims;
    }

    private static IEnumerable<PayrollRefusal> Unsupported(PayslipSources sources) =>
        When(RefusalReason.NotSupported,
            (sources.IsSplitMonth,
                "Kişi bu ay işten çıkıp yeniden girmiş. İki dönemin vergisi birlikte hesaplandığı için bu ayı Ekipzen hesaplamıyor."),
            (sources.Employment.Insurance is not (null or InsuranceStatus.FullCoverage),
                "Sigorta durumu desteklenmiyor. Yalnız tüm sigorta kollarına tabi çalışan hesaplanır."),
            (sources.Employment.Incentive is not (null or InsuranceIncentives.None or InsuranceIncentives.EmployerDiscount),
                "Teşvikli çalışan hesaplanmıyor. Yalnız işveren payındaki genel indirim desteklenir."),
            (sources.History.CarriesPremium(sources.Employment.Month),
                "Önceki iki ayda prim tavanını aşan bir ek ödeme var. Aşan kısım bu ayın primine de girdiği için bu ay hesaplanmıyor."));

    private static IEnumerable<PayrollRefusal> Missing(PayslipSources sources)
    {
        var employment = sources.Employment;
        return When(RefusalReason.InvalidInput,
            (employment.Wage is null, "Ücret girilmemiş."),
            (employment.Totals.PremiumDays is null, "Prim günü hesaplanamamış. Kısmi süreli çalışanın prim gününü Ekipzen bulamıyor."),
            (employment.Insurance is null, "Sigorta durumu seçilmemiş."),
            (employment.Incentive is null, "Teşvik kanun numarası seçilmemiş. Teşvik yoksa \"Teşvik yok\" seçilmeli."),
            (employment.Incentive == InsuranceIncentives.EmployerDiscount && sources.Settings is null,
                "Firmanın işveren indirimi seçilmemiş. Bordro ayarlarından seçin."),
            (employment.Disability is null, "Engellilik derecesi seçilmemiş. Yoksa \"Yok\" seçilmeli."),
            (employment.AppliesMinimumWageExemption is null, "Asgari ücret istisnasının bu işyerinde uygulanıp uygulanmadığı seçilmemiş."),
            (employment.Wage is not null && employment.ExtraPayTotal is null,
                "Puantajdaki ek kazançlardan birinin tutarı bulunamamış."));
    }

    private static IEnumerable<PayrollRefusal> MissingMonths(DateOnly? taxBase, DateOnly? debt) =>
        When(RefusalReason.InvalidInput,
            (taxBase is not null,
                $"{Name(taxBase)} bordrosu onaylı değil ya da bu kişi için hesaplanamamış. Yıl içinde birikmiş vergi matrahını yazın."),
            (debt is not null,
                $"{Name(debt)} ayında icra dosyasına ne kadar kesildiği bilinmiyor. Bu aydan önce kesilen toplamı yazın."));

    private static PayrollInput ToInput(PayslipSources sources, BroughtForward bases, List<GarnishmentClaim> claims)
    {
        var (employment, entered) = (sources.Employment, sources.Entered);
        var totals = employment.Totals;
        return new PayrollInput
        {
            Month = employment.Month,
            Profile = WorkerProfile.Standard,
            MonthlyWage = employment.Wage!.Amount,
            Basis = employment.Wage.Basis,
            PremiumDays = totals.PremiumDays!.Value,
            Rates = PayRates.Restore(employment.Rates),
            OvertimeHours = QuantityOf(employment, PayItem.Overtime),
            ExtraHours = QuantityOf(employment, PayItem.ExtraHours),
            RestDayWorkDays = QuantityOf(employment, PayItem.RestDayWork),
            HolidayWorkDays = QuantityOf(employment, PayItem.HolidayWork),
            Bonus = entered.Bonus,
            TransportAllowance = entered.TransportAllowance,
            OtherEarnings = entered.OtherEarnings,
            MealAllowance = employment.ExtraPay.FirstOrDefault(l => l.Rate.Item == PayItem.DailyMeal)?.Amount ?? 0m,
            MealPayment = sources.Settings?.MealPayment ?? MealPayment.Unspecified,
            MealDays = (int)QuantityOf(employment, PayItem.DailyMeal),
            WorkedDays = totals.WorkedDays,
            Disability = employment.Disability!.Value,
            EmployerDiscount = employment.Incentive == InsuranceIncentives.EmployerDiscount
                ? sources.Settings!.EmployerDiscount
                : EmployerDiscount.None,
            AppliesMinimumWageExemption = employment.AppliesMinimumWageExemption!.Value,
            TaxBaseBefore = bases.TaxBase,
            MinimumWageTaxBaseBefore = bases.MinimumWageTaxBase,
            Garnishments = claims,
            OtherDeductions = entered.OtherDeductions,
        };
    }

    /// <summary>Kapanışta donan miktar; o ay o çalışma yoksa sıfır.</summary>
    private static decimal QuantityOf(ClosedEmployment employment, PayItem item) =>
        employment.ExtraPay.FirstOrDefault(line => line.Rate.Item == item)?.Quantity ?? 0m;

    private static IEnumerable<PayslipNotice> FindNotices(PayslipSources sources, BroughtForward? bases)
    {
        var month = sources.Employment.Month;
        (PayslipNotice Notice, bool Applies)[] all =
        [
            (PayslipNotice.EarlierEmployerNotEntered, bases?.Source == TaxBaseSource.StartedHere),
            (PayslipNotice.EnteredTaxBasesNotUsed, bases?.Source == TaxBaseSource.EarlierPayroll && sources.Entered.HasTaxBases),
            (PayslipNotice.GarnishmentClosedSince, sources.Garnishments.Any(g =>
                g.Status == GarnishmentStatus.Closed && g.ServedOn < month.AddMonths(1) && g.ClosedOn >= month)),
            (PayslipNotice.PremiumCarryUnknown, sources.History.MayCarryPremium(month)),
            (PayslipNotice.TaxBasesOutdated, bases is not null && sources.History.AreOutdated(month, bases)),
        ];
        return all.Where(n => n.Applies).Select(n => n.Notice);
    }

    private static string Name(DateOnly? month) => month?.ToString("MMMM yyyy", Turkish) ?? string.Empty;

    private static IEnumerable<PayrollRefusal> When(RefusalReason reason, params (bool Applies, string Message)[] all) =>
        all.Where(refusal => refusal.Applies).Select(refusal => new PayrollRefusal(reason, refusal.Message));
}
