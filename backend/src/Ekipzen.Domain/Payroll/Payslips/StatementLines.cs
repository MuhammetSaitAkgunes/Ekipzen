namespace Ekipzen.Domain.Payroll.Payslips;

/// <summary>
/// Müşavirin programındaki bordroyla karşılaştırılan kalemler. Adları kanundandır ve veritabanında durur, değişmez; bir
/// programın kendi kalem adı buraya girmez.
/// </summary>
public enum StatementLine
{
    /// <summary>Yemek ve ek ödemeler dahil brüt kazanç.</summary>
    GrossPay,

    PremiumBase,
    EmployeePremium,
    EmployeeUnemployment,
    TaxBase,
    CumulativeTaxBase,

    /// <summary>Asgari ücretin gelir vergisi istisnası.</summary>
    IncomeTaxExemption,

    /// <summary>İstisna düşüldükten sonra kesilen gelir vergisi.</summary>
    IncomeTax,

    StampTaxExemption,

    /// <summary>İstisna düşüldükten sonra kesilen damga vergisi.</summary>
    StampTax,

    /// <summary>İcra ve öteki kesintilerden önceki net.</summary>
    NetPay,

    Garnishments,
    OtherDeductions,
    AmountPayable,

    /// <summary>İndirim düşüldükten sonra işveren sigorta payı.</summary>
    EmployerPremium,

    EmployerUnemployment,

    /// <summary>İşverenin sigorta ve işsizlik payı birlikte: bazı programlar ikisini tek sütunda verir.</summary>
    EmployerPremiumAndUnemployment,
}

/// <param name="Line">Kalem.</param>
/// <param name="Calculated">Ekipzen'in hesabı.</param>
/// <param name="External">Müşavirin programındaki tutar; yazılmamışsa boş.</param>
public sealed record LineComparison(StatementLine Line, decimal Calculated, decimal? External)
{
    public bool Differs => External is { } external && !ExternalStatementTolerance.Matches(Calculated, external);

    public override string ToString() => nameof(LineComparison);
}

public enum ComparisonState
{
    /// <summary>Müşavirin programındaki bordro yazılmamış.</summary>
    NotEntered,

    /// <summary>Yazılan her kalem, kabul edilen fark içinde tutuyor.</summary>
    Matches,

    Differs,

    /// <summary>Bordro hesaplanamadığı için karşılaştırılamıyor.</summary>
    NotCalculated,
}

public static class StatementLines
{
    public static decimal AmountOf(this PayrollStatement statement, StatementLine line) => ByLine[line](statement);

    private static readonly Dictionary<StatementLine, Func<PayrollStatement, decimal>> ByLine = new()
    {
        [StatementLine.GrossPay] = s => s.GrossPay,
        [StatementLine.PremiumBase] = s => s.PremiumBase,
        [StatementLine.EmployeePremium] = s => s.EmployeePremium,
        [StatementLine.EmployeeUnemployment] = s => s.EmployeeUnemployment,
        [StatementLine.TaxBase] = s => s.TaxBase,
        [StatementLine.CumulativeTaxBase] = s => s.CumulativeTaxBase,
        [StatementLine.IncomeTaxExemption] = s => s.IncomeTaxExemption,
        [StatementLine.IncomeTax] = s => s.IncomeTax,
        [StatementLine.StampTaxExemption] = s => s.StampTaxExemption,
        [StatementLine.StampTax] = s => s.StampTax,
        [StatementLine.NetPay] = s => s.NetPay,
        [StatementLine.Garnishments] = s => s.GarnishmentTotal,
        [StatementLine.OtherDeductions] = s => s.OtherDeductions,
        [StatementLine.AmountPayable] = s => s.AmountPayable,
        [StatementLine.EmployerPremium] = s => s.EmployerPremium,
        [StatementLine.EmployerUnemployment] = s => s.EmployerUnemployment,
        [StatementLine.EmployerPremiumAndUnemployment] = s => s.EmployerPremium + s.EmployerUnemployment,
    };
}
