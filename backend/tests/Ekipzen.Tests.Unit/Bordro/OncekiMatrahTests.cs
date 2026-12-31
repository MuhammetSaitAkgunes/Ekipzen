using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Domain.Payroll.WorkPay;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>
/// Dökümden önceki ayların matrahı: vergi matrahı iki sütunun farkıdır, istisnanınki dökümde yoktur. Güvenle bulunamayan
/// istisna matrahı nedeniyle söylenir.
/// </summary>
public sealed class OncekiMatrahTests
{
    /// <summary>2026'da bir ayın asgari ücret matrahı.</summary>
    private const decimal Asgari = 28_075.50m;

    private static readonly DateOnly Kasim = new(2026, 11, 1);

    /// <summary>
    /// Ay ortasında girenin ilk ayı da bütün sayılır (Tebliğ 319, Örnek 7 ve 9). İlk satırın tutarları Ekipzen'in hesabından değil,
    /// başka bir programın bordrosundandır.
    /// </summary>
    [Theory]
    [InlineData("2025-05-01", 38_761.58, 417_556.34, 3_366.16, 10)]
    [InlineData("2026-03-01", 38_250, 344_250, 2_034.90, 8)]
    [InlineData("2026-10-05", 38_250, 71_400, 1_526.17, 1)]
    [InlineData("2026-10-31", 38_250, 39_525, 1_526.17, 1)]
    public void AyniIsyerindeCalisanin_IstisnaMatrahi_AyAyBulunur(string giris, decimal ayin, decimal yilin, decimal vergi, int ay) =>
        Bul(giris, ayin, yilin, vergi).Should().Be(new EarlierTaxBases(yilin - ayin, ay, ay * Asgari, null));

    /// <summary>Asgari ücretlinin vergisi bütünüyle istisnadır; birkaç günlük eksiği ay sayısını değiştirmez.</summary>
    [Theory]
    [InlineData(10 * 28_075.50, null)]
    [InlineData(10 * 28_075.50 - 5_000, null)]
    [InlineData(9 * 28_075.50, TaxBaseDoubt.LooksUnpaid)]
    [InlineData(9 * 28_075.50 + 0.10, TaxBaseDoubt.LooksUnpaid)]
    [InlineData(0, TaxBaseDoubt.LooksUnpaid)]
    public void AsgariUcretli_BirAyiUcretsizGecmisGibiyse_Sorulur(decimal onceki, TaxBaseDoubt? beklenen)
    {
        var bulunan = Bul("2025-01-06", Asgari, onceki + Asgari, 0m)!;

        (bulunan.TaxBase, bulunan.MinimumWageTaxBase, bulunan.Doubt).Should().Be((onceki, 10 * Asgari, beklenen));
    }

    /// <summary>Program başka bir istisna matrahı kullanmışsa kesilen vergi tutmaz: başka işyeri, ücretsiz ay, istisnasız çalışma.</summary>
    [Theory]
    [InlineData(1_526.17, null)]
    [InlineData(1_526.22, null)]
    [InlineData(1_526.23, TaxBaseDoubt.IncomeTaxDiffers)]
    [InlineData(122.40, TaxBaseDoubt.IncomeTaxDiffers)]
    [InlineData(5_737.50, TaxBaseDoubt.IncomeTaxDiffers)]
    public void KesilenVergiTutmuyorsa_Sorulur(decimal vergi, TaxBaseDoubt? beklenen) =>
        Bul("2026-10-05", 38_250m, 71_400m, vergi)!.Doubt.Should().Be(beklenen);

    [Fact]
    public void KesilenVergiYazmiyorsa_Sinanamaz() => Bul("2025-01-06", 38_250m, 420_750m, null)!.Doubt.Should().Be(TaxBaseDoubt.IncomeTaxMissing);

    /// <summary>Kişi bu ay girdiyse önceki matrah başka bir işyerinden gelmiştir; ocakta ise sıfırlanmamıştır.</summary>
    [Theory]
    [InlineData("2026-11-10", 0, null)]
    [InlineData("2026-11-10", 50_000, TaxBaseDoubt.NotEmployedEarlier)]
    public void BuradaOncekiAyiOlmayan(string giris, decimal onceki, TaxBaseDoubt? beklenen)
    {
        var bulunan = Bul(giris, 38_250m, 38_250m + onceki, 1_526.17m)!;

        (bulunan.IsEmpty, bulunan.Months, bulunan.Doubt).Should().Be((onceki == 0m, 0, beklenen));
    }

    [Fact]
    public void Ocakta_OncekiYildanMatrahDevretmez() =>
        Bul("2025-01-06", 38_250m, 420_750m, 2_034.90m, ay: new(2026, 1, 1))!.Doubt.Should().Be(TaxBaseDoubt.NotEmployedEarlier);

    [Fact]
    public void YilIcindeCikipGiren_Sorulur()
    {
        EmploymentPeriod[] donemler = [new(new(2025, 1, 6), new(2026, 3, 31), 0, 0), new(new(2026, 10, 5), null, 0, 0)];

        var bulunan = Oku(donemler, 38_250m, 71_400m, 1_526.17m)!;

        (bulunan.Months, bulunan.Doubt).Should().Be((4, TaxBaseDoubt.Rehired));
        Oku([new(new(2024, 1, 6), new(2025, 3, 31), 0, 0), donemler[1]], 38_250m, 71_400m, 1_526.17m)!.Doubt.Should().BeNull("önceki dönem geçen yıldır");
    }

    [Theory]
    [InlineData(false, null, TaxBaseDoubt.ExemptionNotApplied)]
    [InlineData(true, null, null)]
    [InlineData(true, "2025-01-01", TaxBaseDoubt.ExemptionNotApplied)]
    [InlineData(true, "2026-05-01", TaxBaseDoubt.ExemptionNotApplied)]
    public void IstisnaYilinHerAyindaBuradaUygulanmadiysa_Sorulur(bool buAy, string? uygulanmayan, TaxBaseDoubt? beklenen)
    {
        EmployeePayrollStatus[] durumlar = uygulanmayan is null ? [Durum("2025-01-01", true)] : [Durum(uygulanmayan, false), Durum("2026-08-01", true)];

        Oku([new(new(2025, 1, 6), null, 0, 0)], 38_250m, 420_750m, 3_487.40m, istisna: buAy, durumlar: durumlar)!.Doubt.Should().Be(beklenen);
    }

    /// <summary>Geçen yıl uygulanmayan istisna bu yılı etkilemez.</summary>
    [Fact]
    public void IstisnaYalnizGecenYilUygulanmadiysa_Bulunur() =>
        Oku([new(new(2025, 1, 6), null, 0, 0)], 38_250m, 420_750m, 3_487.40m, durumlar: [Durum("2025-01-01", false), Durum("2026-01-01", true)])!
            .Doubt.Should().BeNull();

    [Fact]
    public void KanuniTutariOlmayanAy_Hesaplanmaz() => Bul("2025-01-06", 1m, 2m, 0m, ay: new(2027, 3, 1)).Should()
        .Be(new EarlierTaxBases(1m, 2, null, TaxBaseDoubt.MonthNotConfirmed));

    /// <summary>Kuruş farkı eksiye düşürmez; gerçekten küçük olan toplam dökümün çelişkisidir.</summary>
    [Theory]
    [InlineData(100.00, 99.97, true, false)]
    [InlineData(100.00, 99.90, false, true)]
    [InlineData(100.00, null, false, false)]
    public void YilToplamiAyinkindenKucukse_MatrahCikmaz(decimal ayin, double? yilin, bool cikar, bool celisir)
    {
        var tutarlar = Tutarlar(ayin, (decimal?)yilin, 0m);

        (EarlierTaxBaseReader.Contradicts(tutarlar), Oku([new(new(2026, 11, 2), null, 0, 0)], tutarlar) is not null).Should().Be((celisir, cikar));
    }

    /// <summary>Kişinin kaydettiği matrah elle yazılmıştır; dokunmadığı dökümden gelmiş kalır. İstekteki işarete bakılmaz.</summary>
    [Fact]
    public void ElleKaydedilenMatrah_DokumdenSayilmaz()
    {
        var dokumden = new MonthlyPayValues { TaxBaseBefore = 5m, MinimumWageTaxBaseBefore = 6m, TaxBasesFromStatement = true };

        (dokumden with { Bonus = 1m, TaxBasesFromStatement = false }).EnteredOver(dokumden).TaxBasesFromStatement.Should().BeTrue();
        (dokumden with { TaxBaseBefore = 7m }).EnteredOver(dokumden).TaxBasesFromStatement.Should().BeFalse();
        dokumden.EnteredOver(MonthlyPayValues.Empty).TaxBasesFromStatement.Should().BeFalse();
    }

    private static EarlierTaxBases? Bul(string giris, decimal ayin, decimal yilin, decimal? vergi, DateOnly? ay = null) =>
        Oku([new(DateOnly.Parse(giris), null, 0, 0)], ayin, yilin, vergi, ay);

    private static EarlierTaxBases? Oku(
        IReadOnlyList<EmploymentPeriod> donemler, decimal ayin, decimal yilin, decimal? vergi, DateOnly? ay = null, bool istisna = true,
        IReadOnlyCollection<EmployeePayrollStatus>? durumlar = null) => Oku(donemler, Tutarlar(ayin, yilin, vergi), ay, istisna, durumlar);

    private static EarlierTaxBases? Oku(
        IReadOnlyList<EmploymentPeriod> donemler, IReadOnlyDictionary<StatementLine, decimal> tutarlar, DateOnly? ay = null, bool istisna = true,
        IReadOnlyCollection<EmployeePayrollStatus>? durumlar = null) =>
        new EarlierTaxBaseReader(StatutoryCalendar.Official).Read(new EarlierTaxBaseSources
        {
            Month = ay ?? Kasim, External = tutarlar, Periods = donemler, AppliesMinimumWageExemption = istisna, Statuses = durumlar ?? [],
        });

    private static Dictionary<StatementLine, decimal> Tutarlar(decimal ayin, decimal? yilin, decimal? vergi) => new[]
        {
            (StatementLine.TaxBase, ayin), (StatementLine.CumulativeTaxBase, yilin), (StatementLine.IncomeTax, vergi),
        }.Where(t => t.Item2 is not null).ToDictionary(t => t.Item1, t => t.Item2!.Value);

    private static EmployeePayrollStatus Durum(string baslangic, bool istisna) => new()
    {
        EffectiveFrom = DateOnly.Parse(baslangic), AppliesMinimumWageExemption = istisna, CreatedAtUtc = default, CreatedByUserId = "x",
    };
}
