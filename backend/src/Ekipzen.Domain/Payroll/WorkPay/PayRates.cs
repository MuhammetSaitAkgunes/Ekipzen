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
    public static PayRates Statutory(DateOnly month) => Of([], null, month, DateOnly.MinValue);

    /// <param name="rules">Firmanın ve en az bu personelin kuralları, kalemleriyle okunmuş.</param>
    /// <param name="employeeId">Boşsa firmanın geneli.</param>
    /// <param name="month">Ayın ilk günü.</param>
    /// <param name="contractStart"><see cref="PayTerms.ContractStart"/>; kişinin daha eski kuralları sayılmaz.</param>
    public static PayRates Of(IReadOnlyCollection<PayRule> rules, int? employeeId, DateOnly month, DateOnly contractStart)
    {
        PayRule[] personal = employeeId is null ? [] : [.. rules.Where(rule => rule.EmployeeId == employeeId)];
        var own = personal.InForce(month, contractStart);
        var company = rules.Where(rule => rule.EmployeeId is null).InForce(month, DateOnly.MinValue);
        return new PayRates(PayItemCatalog.Items
            .Select(item =>
                Written(own, item, month, PayRateSource.Employee)
                ?? Written(company, item, month, PayRateSource.Company)
                ?? (item.LawOn(month) is { } law ? new AppliedRate(item.Item, law.Value, PayRateSource.Law) : null))
            .OfType<AppliedRate>(), own is null && personal.InForce(month, DateOnly.MinValue) is { Values.Count: > 0 });
    }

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

    /// <summary>
    /// Kanunun gerisinde kalan değer kaydedilemez; kanun sonradan değiştiyse de uygulanmaz, bir üstteki değere bakılır.
    /// </summary>
    private static AppliedRate? Written(PayRule? rule, PayItemDefinition item, DateOnly month, PayRateSource source) =>
        rule is not null && rule.Values.TryGetValue(item.Item, out var value) && !item.FallsShort(value, month)
            ? new AppliedRate(item.Item, value, source)
            : null;
}
