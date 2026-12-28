namespace Ekipzen.Domain.Payroll;

/// <summary>
/// Müşavirin kullandığı programın bordrosuyla karşılaştırırken kalem başına görmezden gelinen fark. Yalnız
/// karşılaştırmada kullanılır; Ekipzen'in kendi hesabı ve resmî örnekler kuruşu kuruşuna tutar.
/// </summary>
public static class ExternalStatementTolerance
{
    public const decimal PerLine = 0.05m;

    public static bool Matches(decimal calculated, decimal external) => Math.Abs(calculated - external) <= PerLine;
}
