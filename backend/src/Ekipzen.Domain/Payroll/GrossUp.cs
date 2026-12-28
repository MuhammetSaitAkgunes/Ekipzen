namespace Ekipzen.Domain.Payroll;

/// <summary>Net kararlaştırılan tutarın brütünü bulur.</summary>
internal static class GrossUp
{
    /// <summary>Kalemleri sırayla brütleştirir; her kalemden sonra toplam net, o ana kadarki net tutarların toplamıdır.</summary>
    public static Earnings Solve(Earnings agreed, Func<Earnings, decimal> netOf)
    {
        var gross = new Earnings();
        var target = 0m;
        foreach (var kind in Enum.GetValues<EarningKind>().Where(kind => agreed[kind] > 0m))
        {
            target += agreed[kind];
            gross = gross.With(kind, SmallestGross(target, amount => netOf(gross.With(kind, amount))));
        }

        return gross;
    }

    /// <remarks>
    /// Brüt bir kuruş artınca kesintilerin toplamı azalmaz, yani net en çok bir kuruş artar. Bu yüzden netin hedefin
    /// altından üstüne geçtiği yerde net hedefe tam eşittir; arama kuruş farkı bırakamaz.
    /// </remarks>
    private static decimal SmallestGross(decimal target, Func<decimal, decimal> netOf)
    {
        var below = 0m;
        var enough = target;
        while (netOf(enough) < target)
        {
            below = enough;
            enough *= 2m;
        }

        while (enough - below > Kurus.One)
        {
            var middle = Kurus.Round((below + enough) / 2m);
            (below, enough) = netOf(middle) < target ? (middle, enough) : (below, middle);
        }

        return enough;
    }
}
