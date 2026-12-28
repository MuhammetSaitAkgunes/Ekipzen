using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Uygulanan değerin nereden geldiği.</summary>
public enum PayRateSource
{
    Law,
    Company,
    Employee,
}

public sealed record AppliedRate(PayItem Item, decimal Value, PayRateSource Source);

/// <summary>
/// Bir kişinin bir ayında geçerli hesap değerleri ve tutarın formülü. Puantajın hesabı da bordro da bunu kullanır.
/// </summary>
public sealed class PayRates
{
    private readonly Dictionary<PayItem, AppliedRate> _rates;

    private PayRates(IEnumerable<AppliedRate> rates, bool hasLapsedRule)
    {
        _rates = rates.ToDictionary(rate => rate.Item);
        HasLapsedRule = hasLapsedRule;
    }

    /// <summary>Kişinin önceki çalışma döneminden kalan, bu dönemde sayılmayan ve yerine yenisi yazılmamış kuralı var.</summary>
    public bool HasLapsedRule { get; }

    /// <summary>Bütün kalemler, ekrandaki sırayla. Kimsenin değer yazmadığı ve kanunda da olmayan kalem yoktur.</summary>
    public IReadOnlyCollection<AppliedRate> All => _rates.Values;

    /// <summary>Hiçbir sözleşme şartı yokken.</summary>
    public static PayRates Statutory(DateOnly month) => OfCompany([], month);

    /// <summary>Firmanın geneli.</summary>
    /// <param name="rules">Firmanın kuralları; kişilerinki varsa sayılmaz.</param>
    /// <param name="month">Ayın ilk günü.</param>
    public static PayRates OfCompany(IEnumerable<PayRule> rules, DateOnly month) => Of(rules, null, month, hasLapsedRule: false);

    /// <summary>Kişinin, ayda çalıştığı bir dönemi.</summary>
    /// <param name="rules">Firmanın ve en az bu personelin kuralları.</param>
    /// <param name="employeeId">Kişi.</param>
    /// <param name="periods">Kişinin bütün çalışma dönemleri, eskiden yeniye.</param>
    /// <param name="period">Onlardan biri; önceki dönemin kuralı bunda sayılmaz.</param>
    /// <param name="month">Ayın ilk günü.</param>
    public static PayRates OfEmployee(
        IReadOnlyCollection<PayRule> rules, int employeeId, IReadOnlyList<EmploymentPeriod> periods, EmploymentPeriod period,
        DateOnly month)
    {
        PayRule[] personal = [.. rules.Where(rule => rule.EmployeeId == employeeId)];
        var own = personal.InForce(periods, period, month);
        return Of(rules, own, month, own is null && personal.InForce(month) is { Values.Count: > 0 });
    }

    /// <summary>Kapanan ayda dondurulmuş değerler.</summary>
    public static PayRates Restore(IEnumerable<AppliedRate> rates) => new(rates, hasLapsedRule: false);

    public AppliedRate? Find(PayItem item) => _rates.GetValueOrDefault(item);

    /// <param name="item">Kalem.</param>
    /// <param name="quantity">Saat ya da gün.</param>
    /// <param name="monthlyWage">Tam ayın ücreti. Yemek tutarı ücrete bağlı değildir.</param>
    public decimal AmountOf(PayItem item, decimal quantity, decimal monthlyWage) => PayItemCatalog.Of(item).Unit switch
    {
        PayUnit.HourlyWage => Kurus.Round(monthlyWage * quantity * _rates[item].Value / _rates[PayItem.MonthlyHours].Value),
        PayUnit.DailyWage => Kurus.Round(monthlyWage * quantity * _rates[item].Value / PayrollCalculator.FullMonthDays),
        PayUnit.Money => Kurus.Round(quantity * _rates[item].Value),
        _ => throw new ArgumentOutOfRangeException(nameof(item), item, "Bu kalemin tutarı yoktur."),
    };

    private static PayRates Of(IEnumerable<PayRule> rules, PayRule? own, DateOnly month, bool hasLapsedRule)
    {
        var company = rules.Where(rule => rule.EmployeeId is null).InForce(month);
        return new PayRates(PayItemCatalog.Items
            .Select(item =>
                Written(own, item, month, PayRateSource.Employee)
                ?? Written(company, item, month, PayRateSource.Company)
                ?? (item.LawOn(month) is { } law ? new AppliedRate(item.Item, law.Value, PayRateSource.Law) : null))
            .OfType<AppliedRate>(), hasLapsedRule);
    }

    /// <summary>
    /// Kanunun gerisinde kalan değer kaydedilemez; kanun sonradan değiştiyse de uygulanmaz, bir üstteki değere bakılır.
    /// </summary>
    private static AppliedRate? Written(PayRule? rule, PayItemDefinition item, DateOnly month, PayRateSource source) =>
        rule is not null && rule.Values.TryGetValue(item.Item, out var value) && !item.FallsShort(value, month)
            ? new AppliedRate(item.Item, value, source)
            : null;
}
