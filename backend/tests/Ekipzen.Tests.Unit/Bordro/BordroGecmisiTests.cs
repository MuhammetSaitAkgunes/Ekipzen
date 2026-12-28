using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.Payslips;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>Önceki aylardan devredenler. Eksik ay hiçbir durumda sıfır sayılmaz.</summary>
public sealed class BordroGecmisiTests
{
    private static readonly DateOnly Kasim = new(2026, 11, 1);

    /// <summary>Çalışılmayan aylar atlanır; matrah yılın çalışılan son ayından devreder.</summary>
    [Theory]
    [InlineData("2025-01-06", null, null, "2026-10-01")]
    [InlineData("2026-11-02", null, null, null)]
    [InlineData("2026-10-31", null, null, "2026-10-01")]
    [InlineData("2025-01-06", "2026-06-30", "2026-11-05", "2026-06-01")]
    [InlineData("2025-01-06", "2025-12-31", "2026-11-05", null)]
    public void SonCalisilanAy_DonemlerdenBulunur(string giris, string? cikis, string? donus, string? beklenen)
    {
        var son = PayrollHistory.LastWorkedMonth(Donemler(giris, cikis, donus), Kasim);

        son.Should().Be(beklenen is null ? null : DateOnly.Parse(beklenen));
    }

    [Fact]
    public void Ocak_SifirdanBaslar_OncekiYilAranmaz()
    {
        var matrah = new PayrollHistory(Donemler("2020-01-06"), [], new Dictionary<DateOnly, MonthlyPayValues>()).FindTaxBases(new(2026, 1, 1), out var eksik);

        (matrah, eksik).Should().Be((new BroughtForward(0m, 0m, TaxBaseSource.YearStart), null));
    }

    [Fact]
    public void BordrosuOlmayanAy_AdiylaDoner()
    {
        Gecmis([]).FindTaxBases(Kasim, out var eksik).Should().BeNull();

        eksik.Should().Be(new DateOnly(2026, 10, 1));
    }

    /// <summary>
    /// Yazılan toplam, yazıldığı aydan öncesini anlatır; o aydan bu yana onaylı bordrolardan eklenir. Yeni yazılan toplam eskisinin
    /// yerine geçer.
    /// </summary>
    [Fact]
    public void IcraToplami_EnSonYazilandanSayilir_AradakiAyEksikseBulunmaz()
    {
        DateOnly eylul = new(2026, 9, 1), ekim = new(2026, 10, 1), teblig = new(2026, 8, 20);
        var yazilan = new Dictionary<DateOnly, MonthlyPayValues>
        {
            [eylul] = new() { PaidDebts = [new(1, 500m)] }, [Kasim] = new() { PaidDebts = [new(1, 2_000m), new(2, 9m)] },
        };

        Gecmis(yazilan).FindPaidDebt(1, teblig, Kasim, out _).Should().Be(2_000m);
        Gecmis(yazilan).FindPaidDebt(1, teblig, eylul, out _).Should().Be(500m);
        Gecmis(yazilan).FindPaidDebt(1, teblig, ekim, out var eksik).Should().BeNull();
        eksik.Should().Be(eylul);
        Gecmis([]).FindPaidDebt(1, teblig, Kasim, out eksik).Should().BeNull();
        eksik.Should().Be(new DateOnly(2026, 8, 1), "ilk eksik ay söylenir");
        Gecmis([]).FindPaidDebt(1, new(2026, 11, 3), Kasim, out _).Should().Be(0m, "bu ay tebliğ edilen dosyaya önce kesilmiş olamaz");
    }

    private static PayrollHistory Gecmis(Dictionary<DateOnly, MonthlyPayValues> yazilan) => new(Donemler("2025-01-06"), [], yazilan);

    private static EmploymentPeriod[] Donemler(string giris, string? cikis = null, string? donus = null) =>
    [
        new(DateOnly.Parse(giris), cikis is null ? null : DateOnly.Parse(cikis), 0, 0),
        .. donus is null ? Array.Empty<EmploymentPeriod>() : [new EmploymentPeriod(DateOnly.Parse(donus), null, 0, 0)],
    ];
}
