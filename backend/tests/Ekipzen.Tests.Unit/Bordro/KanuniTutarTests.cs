using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Statutory;
using FluentAssertions;
using static Ekipzen.Tests.Unit.Bordro.BordroOrnegi;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>Kanuni tutarların kendisi ve ÇSGB'nin yayımladığı net ücret ile işveren maliyeti.</summary>
public sealed class KanuniTutarTests
{
    private static readonly DateOnly Ocak2027 = new(2027, 1, 1);

    [Theory]
    [InlineData(EmployerDiscount.Manufacturing, 5_532.53, 39_223.13)]
    [InlineData(EmployerDiscount.General, 6_523.43, 40_214.03)]
    [InlineData(EmployerDiscount.None, 7_184.03, 40_874.63)]
    public void AsgariUcret2026_ResmiNetVeMaliyetleAyni(EmployerDiscount indirim, decimal isverenPayi, decimal maliyet)
    {
        var bordro = Hesapla(Girdi(33_030m) with { Month = new DateOnly(2026, 1, 1), EmployerDiscount = indirim });

        (bordro.EmployeePremium, bordro.EmployeeUnemployment, bordro.IncomeTax, bordro.StampTax, bordro.NetPay)
            .Should().Be((4_624.20m, 330.30m, 0m, 0m, 28_075.50m));
        (bordro.EmployerPremium, bordro.EmployerUnemployment, bordro.EmployerCost)
            .Should().Be((isverenPayi, 660.60m, maliyet));
    }

    /// <summary>
    /// 2027'nin tarifesi bekleniyor; asgari ücretlide vergi çıkmadığı için resmî net ve maliyet 2026 tarifesiyle de
    /// denenebilir. Dönem yalnız bu testte kesinleşmiş sayılır.
    /// </summary>
    [Theory]
    [InlineData(EmployerDiscount.Manufacturing, 7_196.81, 51_022.13)]
    [InlineData(EmployerDiscount.General, 8_485.79, 52_311.11)]
    [InlineData(EmployerDiscount.None, 9_345.11, 53_170.43)]
    public void AsgariUcret2027_ResmiNetVeMaliyetleAyni(EmployerDiscount indirim, decimal isverenPayi, decimal maliyet)
    {
        var donem = StatutoryCalendar.Official.Find(Ocak2027)! with
        {
            VerifiedOn = new DateOnly(2026, 12, 28),
            Awaiting = [],
            Tax = StatutoryCalendar.Official.Find(new DateOnly(2026, 12, 1))!.Tax,
        };
        var bordro = new PayrollCalculator(new StatutoryCalendar([donem]))
            .Hesapla(Girdi(42_966m) with { Month = Ocak2027, EmployerDiscount = indirim });

        (bordro.EmployeePremium, bordro.EmployeeUnemployment, bordro.NetPay)
            .Should().Be((6_015.24m, 429.66m, 36_521.10m));
        (bordro.EmployerPremium, bordro.EmployerUnemployment, bordro.EmployerCost)
            .Should().Be((isverenPayi, 859.32m, maliyet));
    }

    [Fact]
    public void KesinlesmemisAy_EskiTutarlaHesaplanmaz_BekleneniSoyler()
    {
        var sonuc = Hesap.Calculate(Girdi(50_000m) with { Month = Ocak2027 });

        sonuc.Statement.Should().BeNull();
        sonuc.Refusals.Should().ContainSingle().Which.Should().Match<PayrollRefusal>(ret =>
            ret.Reason == RefusalReason.MonthNotConfirmed && ret.Message.Contains("vergi dilimleri"));
    }

    [Theory]
    [InlineData(2025, 12)]
    [InlineData(2028, 1)]
    public void KayitliOlmayanAy_EnYakinDonemleHesaplanmaz(int yil, int ay) =>
        Hesap.Calculate(Girdi(50_000m) with { Month = new DateOnly(yil, ay, 1) })
            .Refusals.Should().ContainSingle().Which.Reason.Should().Be(RefusalReason.MonthNotConfirmed);

    /// <summary>Tutarları tam olsa da kaynağıyla karşılaştırılmamış ya da metin bekleyen dönem hesaba girmez.</summary>
    [Fact]
    public void KarsilastirilmamisYaDaMetinBekleyenDonem_HesabaGirmez()
    {
        var tam = StatutoryCalendar.Official.Find(new DateOnly(2026, 12, 1))!;

        foreach (var donem in new[] { tam with { VerifiedOn = null }, tam with { Awaiting = ["SGK genelgesi"] } })
        {
            new PayrollCalculator(new StatutoryCalendar([donem])).Calculate(Girdi(50_000m))
                .Refusals.Should().ContainSingle().Which.Reason.Should().Be(RefusalReason.MonthNotConfirmed);
        }
    }

    [Fact]
    public void Donemler_BoslukBirakmazCakismaz_HepsininKaynagiVar()
    {
        var donemler = StatutoryCalendar.Official.Periods;

        donemler.Zip(donemler.Skip(1)).Should().OnlyContain(ikili => ikili.First.LastMonth.AddMonths(1) == ikili.Second.From);
        donemler.Should().OnlyContain(donem => donem.Sources.Count > 0);
        donemler.Should().OnlyContain(donem => donem.IsConfirmed != donem.Awaiting.Count > 0);
        donemler.Should().OnlyContain(donem => donem.Premium.MonthlyCeiling == donem.MonthlyMinimumWage * 9);
    }

    [Fact]
    public void Tarife_SirasizYaDaSinirliBitenDilimleKurulamaz()
    {
        FluentActions.Invoking(() => new IncomeTaxTariff(new TaxBracket(200m, 0.1m), new TaxBracket(100m, 0.2m), new TaxBracket(null, 0.3m)))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new IncomeTaxTariff(new TaxBracket(200m, 0.1m))).Should().Throw<ArgumentException>();
    }
}
