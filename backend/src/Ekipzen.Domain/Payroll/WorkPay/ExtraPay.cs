using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Personelin bir ayda geçerli ücreti.</summary>
public sealed record WageTerms(decimal Amount, WageBasis Basis)
{
    /// <summary>Record'un kendi metni bütün alanları yazar; ücret günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(WageTerms);
}

/// <param name="Rate">Uygulanan değer ve kaynağı.</param>
/// <param name="Quantity">Saat ya da gün; puantajdan bulunamadıysa boş.</param>
/// <param name="Amount">Hesaplanamadıysa boş; nedeni <see cref="ExtraPay.Notices"/> içindedir.</param>
public sealed record PayLine(AppliedRate Rate, decimal? Quantity, decimal? Amount)
{
    public override string ToString() => nameof(PayLine);
}

public enum PayNotice
{
    WageMissing,

    WageUnreadable,

    /// <summary>Kısmi süreli çalışanın saat ücreti, ona göre bir aylık saat yazılmadan bulunamaz.</summary>
    PartTimeHoursMissing,

    /// <summary>Haftalık düzen, saat ücretinin bölündüğü saatin karşılığından kısa: saat ücreti düşük çıkıyor olabilir.</summary>
    MonthlyHoursAboveSchedule,

    /// <summary>Aylık saat, haftalık düzenin karşılığından çok küçük: yanlış yazılmış ya da düzen değişince kalmış olabilir.</summary>
    MonthlyHoursBelowSchedule,

    /// <summary>Tatil çalışmasının günlük çalışma süresini aşan kısmı yazılmamış fazla çalışmadır, hesapta yoktur.</summary>
    RestWorkBeyondDay,

    /// <summary>Çalışılan gün belirsiz olduğu için yemek günü de belirsiz.</summary>
    MealDaysUnknown,

    /// <summary>Kişinin önceki çalışma dönemindeki kuralı bu dönemde sayılmıyor, yenisi de yazılmamış.</summary>
    EmployeeRuleLapsed,
}

/// <summary>
/// Bir ayın aylık ücrete eklenen kazançları: puantajdaki miktar, uygulanan oran ve tutar. Bordro değildir; vergi, prim,
/// kesinti ve aylık ücretin kendisi burada yoktur. Saklanmaz, okunurken hesaplanır.
/// </summary>
public sealed class ExtraPay
{
    private const decimal MinutesInHour = 60m;

    /// <summary>
    /// Aylık saat, düzenin karşılığının bu payından azsa uyarılır. Kanundan değil: 45 saatlik işyerinde kullanılan 200 ve
    /// 187,5 uyarısız kalsın, düzen değişince unutulan saat yakalansın diye seçildi.
    /// </summary>
    private const decimal SmallestShareOfSchedule = 0.8m;

    private readonly TimesheetTotals _totals;
    private readonly PayRates _rates;
    private readonly WageTerms? _wage;

    private ExtraPay(TimesheetTotals totals, PayRates rates, WageTerms? wage, bool isWageUnreadable)
    {
        (_totals, _rates, _wage) = (totals, rates, wage);
        Lines = [.. FindLines()];
        Total = Lines.Any(line => line.Amount is null) ? null : Lines.Sum(line => line.Amount!.Value);
        Notices = [.. FindNotices(isWageUnreadable)];
    }

    /// <summary>Yalnız o ay karşılığı olan kalemler.</summary>
    public IReadOnlyList<PayLine> Lines { get; }

    /// <summary>Bir satırın bile tutarı bulunamadıysa boş: eksik toplam tam sanılırdı.</summary>
    public decimal? Total { get; }

    public IReadOnlyList<PayNotice> Notices { get; }

    /// <param name="totals">Ayın puantaj toplamları.</param>
    /// <param name="rates">O ay geçerli oranlar.</param>
    /// <param name="wage">O ay geçerli ücret; yoksa ya da okunamıyorsa boş.</param>
    /// <param name="isWageUnreadable">Ücret kayıtlı ama açılamıyor.</param>
    public static ExtraPay Calculate(TimesheetTotals totals, PayRates rates, WageTerms? wage, bool isWageUnreadable = false) =>
        new(totals, rates, wage, isWageUnreadable);

    /// <summary>Saat ücretiyle hesaplanan bir kalem var mı? Bölen yalnız onlarda işe yarar.</summary>
    public static bool UsesHourlyWage(IEnumerable<PayLine> lines) => lines.Any(line => UnitOf(line) == PayUnit.HourlyWage);

    private bool IsHourly => UsesHourlyWage(Lines);

    private bool UsesWage => Lines.Any(line => UnitOf(line) != PayUnit.Money);

    /// <summary>Aylık saat, kişinin haftalık düzeninin karşılığından büyük ya da düzeni bilinmiyor.</summary>
    private bool ExceedsSchedule =>
        _totals.WeeklyMinutes is not { } week || _rates.Find(PayItem.MonthlyHours)!.Value > WorkTimeRules.MonthlyHours(week);

    private bool FallsFarBelowSchedule =>
        _totals.WeeklyMinutes is { } week
        && _rates.Find(PayItem.MonthlyHours)!.Value < WorkTimeRules.MonthlyHours(week) * SmallestShareOfSchedule;

    private bool LacksPartTimeHours => _totals.IsPartTime && ExceedsSchedule;

    private IEnumerable<PayLine> FindLines()
    {
        (PayItem Item, decimal? Quantity)[] worked =
        [
            (PayItem.Overtime, _totals.OvertimeMinutes / MinutesInHour),
            (PayItem.ExtraHours, _totals.ExtraHoursMinutes / MinutesInHour),
            (PayItem.RestDayWork, _totals.RestDayWorkDays),
            // Arifenin yalnız öğleden sonrası tatildir.
            (PayItem.HolidayWork, _totals.HolidayWorkDays - (_totals.HolidayWorkHalfDays / 2m)),
            (PayItem.DailyMeal, _totals.MealDays),
        ];
        return
            from work in worked
            let rate = _rates.Find(work.Item)
            where rate is { Value: > 0m } && work.Quantity != 0m
            select new PayLine(rate, work.Quantity, AmountOf(work.Item, work.Quantity));
    }

    private decimal? AmountOf(PayItem item, decimal? quantity) => (PayItemCatalog.Of(item).Unit, quantity, _wage) switch
    {
        (_, null, _) => null,
        (PayUnit.Money, { } days, _) => _rates.AmountOf(item, days, 0m),
        (_, _, null) => null,
        (PayUnit.HourlyWage, _, _) when LacksPartTimeHours => null,
        (_, { } worked, { } wage) => _rates.AmountOf(item, worked, wage.Amount),
    };

    private IEnumerable<PayNotice> FindNotices(bool isWageUnreadable)
    {
        var lacksWage = UsesWage && _wage is null;
        (PayNotice Notice, bool Applies)[] all =
        [
            (PayNotice.WageMissing, lacksWage && !isWageUnreadable),
            (PayNotice.WageUnreadable, lacksWage && isWageUnreadable),
            (PayNotice.PartTimeHoursMissing, IsHourly && LacksPartTimeHours),
            (PayNotice.MonthlyHoursAboveSchedule,
                IsHourly && !_totals.IsPartTime && _totals.WeeklyMinutes is not null && ExceedsSchedule),
            (PayNotice.MonthlyHoursBelowSchedule, IsHourly && FallsFarBelowSchedule),
            (PayNotice.RestWorkBeyondDay, _totals.RestWorkExcessMinutes > 0),
            (PayNotice.MealDaysUnknown, Lines.Any(line => line.Quantity is null)),
            (PayNotice.EmployeeRuleLapsed, _rates.HasLapsedRule),
        ];
        return all.Where(found => found.Applies).Select(found => found.Notice);
    }

    private static PayUnit UnitOf(PayLine line) => PayItemCatalog.Of(line.Rate.Item).Unit;
}
