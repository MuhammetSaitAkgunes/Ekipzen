namespace Ekipzen.Domain.Payroll;

/// <summary>Kazanç kalemleri. Netten brüte giderken bu sırayla brütleştirilir.</summary>
public enum EarningKind
{
    Wage,
    Overtime,
    ExtraHours,
    RestDayWork,
    HolidayWork,
    Bonus,
    Transport,
    Other,
    Meal,
}

/// <summary>Kalem kalem kazanç. Tutarlar her zaman kuruşa yuvarlıdır.</summary>
public sealed class Earnings
{
    /// <summary>Ücret sayılan kalemler; prim tavanını aşan kısımları sonraki aya devretmez.</summary>
    private static readonly EarningKind[] WageKinds =
        [EarningKind.Wage, EarningKind.Overtime, EarningKind.ExtraHours, EarningKind.RestDayWork, EarningKind.HolidayWork];

    private readonly decimal[] _amounts = new decimal[Enum.GetValues<EarningKind>().Length];

    public decimal this[EarningKind kind]
    {
        get => _amounts[(int)kind];
        init => _amounts[(int)kind] = Kurus.Round(value);
    }

    public decimal Total => _amounts.Sum();

    public static Earnings Of(IReadOnlyDictionary<EarningKind, decimal> amounts) =>
        amounts.Aggregate(new Earnings(), (earnings, amount) => earnings.With(amount.Key, amount.Value));

    /// <summary>Prim tavanını aşarsa aşan kısmı sonraki iki aya devreden, ücret dışı ödemeler.</summary>
    internal decimal BeyondWage => Total - WageKinds.Sum(kind => this[kind]);

    internal Earnings With(EarningKind kind, decimal amount)
    {
        var changed = new Earnings { [kind] = amount };
        for (var i = 0; i < _amounts.Length; i++)
        {
            changed._amounts[i] = i == (int)kind ? changed._amounts[i] : _amounts[i];
        }

        return changed;
    }
}

internal static class Kurus
{
    public const decimal One = 0.01m;

    /// <summary>Yarım kuruş yukarı: resmî örneklerin yuvarlaması.</summary>
    public static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}
