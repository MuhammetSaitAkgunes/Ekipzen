namespace Ekipzen.Domain.Payroll;

/// <summary>
/// Luca'nın dökümüyle karşılaştırırken kalem başına görmezden gelinen fark. Yalnız karşılaştırmada kullanılır;
/// Ekipzen'in kendi hesabı ve resmî örnekler kuruşu kuruşuna tutar.
/// </summary>
public static class LucaTolerance
{
    public const decimal PerLine = 0.05m;

    public static bool Matches(decimal calculated, decimal luca) => Math.Abs(calculated - luca) <= PerLine;
}
