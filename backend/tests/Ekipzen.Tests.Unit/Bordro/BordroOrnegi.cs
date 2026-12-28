using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Statutory;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Bordro;

internal static class BordroOrnegi
{
    public static readonly PayrollCalculator Hesap = new(StatutoryCalendar.Official);

    /// <summary>Kasım 2026, tam ay, brüt ücret, tek işveren, hiçbir özel durumu yok.</summary>
    public static PayrollInput Girdi(decimal ucret, int gun = 30) => new()
    {
        Month = new DateOnly(2026, 11, 1),
        Profile = WorkerProfile.Standard,
        MonthlyWage = ucret,
        Basis = WageBasis.Gross,
        PremiumDays = gun,
        Disability = DisabilityDegree.None,
        EmployerDiscount = EmployerDiscount.None,
        AppliesMinimumWageExemption = true,
        TaxBaseBefore = 0m,
        MinimumWageTaxBaseBefore = 0m,
    };

    public static PayrollStatement Hesapla(this PayrollCalculator hesap, PayrollInput girdi)
    {
        var sonuc = hesap.Calculate(girdi);
        sonuc.Refusals.Should().BeEmpty();
        return sonuc.Statement!;
    }

    public static PayrollStatement Hesapla(PayrollInput girdi) => Hesap.Hesapla(girdi);
}
