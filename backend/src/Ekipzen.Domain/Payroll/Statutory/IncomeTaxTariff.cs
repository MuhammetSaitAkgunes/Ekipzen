namespace Ekipzen.Domain.Payroll.Statutory;

/// <summary>Tarifenin bir dilimi.</summary>
/// <param name="UpTo">Dilimin üst sınırı (yıl içi toplam matrah); son dilimde boştur.</param>
/// <param name="Rate">Kesir: %15 için 0,15.</param>
public sealed record TaxBracket(decimal? UpTo, decimal Rate);

/// <summary>Ücretlere uygulanan artan oranlı gelir vergisi tarifesi.</summary>
public sealed class IncomeTaxTariff
{
    private readonly IReadOnlyList<TaxBracket> _brackets;

    /// <param name="brackets">Küçükten büyüğe; yalnız sonuncunun üst sınırı boştur.</param>
    public IncomeTaxTariff(params IReadOnlyList<TaxBracket> brackets)
    {
        var limits = brackets.SkipLast(1).Select(bracket => bracket.UpTo ?? 0m).Prepend(0m).ToList();
        if (brackets.Count == 0 || brackets[^1].UpTo is not null || limits.Zip(limits.Skip(1)).Any(pair => pair.First >= pair.Second))
        {
            throw new ArgumentException("Dilimler artan sırada olmalı ve son dilim sınırsız kalmalı.", nameof(brackets));
        }

        _brackets = brackets;
    }

    /// <summary>Yılbaşından beri biriken matrahın toplam vergisi. Yuvarlanmaz; aylık vergi iki toplamın farkıdır.</summary>
    public decimal TaxOn(decimal cumulativeBase)
    {
        var tax = 0m;
        var from = 0m;
        foreach (var bracket in _brackets)
        {
            var to = Math.Min(cumulativeBase, bracket.UpTo ?? cumulativeBase);
            tax += Math.Max(to - from, 0m) * bracket.Rate;
            from = bracket.UpTo ?? from;
        }

        return tax;
    }
}
