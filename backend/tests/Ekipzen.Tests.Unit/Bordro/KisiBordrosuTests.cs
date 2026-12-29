using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Tests.Unit.EkKazanc;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>Kapanmış aydan bir kişinin bordrosu: neyin nereden geldiği ve neden hesaplanamadığı.</summary>
public sealed class KisiBordrosuTests
{
    private static readonly DateOnly Kasim = new(2026, 11, 1);
    private static readonly PayslipCalculator Hesap = new(BordroOrnegi.Hesap);
    private static readonly MonthlyPayValues Matrah = new() { TaxBaseBefore = 100_000m, MinimumWageTaxBaseBefore = 90_000m };

    [Fact]
    public void KapananAyinDegerleri_HesabaOlduguGibiGirer()
    {
        AppliedRate mesai = new(PayItem.Overtime, 2m, PayRateSource.Company), yemek = new(PayItem.DailyMeal, 300m, PayRateSource.Company);
        var kaynak = Kaynak() with
        {
            Employment = Donem() with { Rates = [.. PayRates.Statutory(Kasim).All.Where(o => o.Item != PayItem.Overtime), mesai, yemek], ExtraPay = [new(mesai, 3m, 1_200m), new(yemek, 20m, 6_000m)], ExtraPayTotal = 7_200m },
            Entered = Matrah with { Bonus = 1_000m, TransportAllowance = 200m, OtherEarnings = 300m, OtherDeductions = 400m },
            Settings = Ayar(MealPayment.Card, EmployerDiscount.Manufacturing),
        };

        var bordro = Hesap.Calculate(kaynak);

        bordro.Refusals.Should().BeEmpty();
        bordro.Input.Should().BeEquivalentTo(new
        {
            Month = Kasim, MonthlyWage = 45_000m, Basis = WageBasis.Gross, PremiumDays = 30, WorkedDays = 21, OvertimeHours = 3m, Bonus = 1_000m,
            TransportAllowance = 200m, OtherEarnings = 300m, OtherDeductions = 400m, MealAllowance = 6_000m, MealDays = 20,
            MealPayment = MealPayment.Card, EmployerDiscount = EmployerDiscount.Manufacturing, TaxBaseBefore = 100_000m,
            MinimumWageTaxBaseBefore = 90_000m, AppliesMinimumWageExemption = true,
        });
        bordro.Input!.Rates!.All.Should().Contain(mesai);
        bordro.TaxBasesFrom.Should().Be(TaxBaseSource.Entered);
    }

    public static TheoryData<string, Func<ClosedEmployment, ClosedEmployment>> EksikAlanlar => new()
    {
        { "Ücret girilmemiş", d => d with { Wage = null } },
        { "Prim günü", d => d with { Totals = d.Totals with { PremiumDays = null } } },
        { "Sigorta durumu seçilmemiş", d => d with { Insurance = null } },
        { "Sigorta durumu desteklenmiyor", d => d with { Insurance = Enum.GetValues<InsuranceStatus>().First(s => s != InsuranceStatus.FullCoverage) } },
        { "Teşvik kanun numarası", d => d with { Incentive = null } },
        { "Teşvikli çalışan", d => d with { Incentive = "06111" } },
        { "Engellilik", d => d with { Disability = null } },
        { "Asgari ücret istisnası", d => d with { AppliesMinimumWageExemption = null } },
        { "ek kazanç", d => d with { ExtraPayTotal = null } },
    };

    /// <summary>Kabul ölçütü: eksik bilgi uydurulmaz, kişi nedeniyle birlikte hesaplanmamış döner.</summary>
    [Theory]
    [MemberData(nameof(EksikAlanlar))]
    public void EksikBilgi_NedeniyleReddedilir(string neden, Func<ClosedEmployment, ClosedEmployment> boz)
    {
        var bordro = Hesap.Calculate(Kaynak() with { Employment = boz(Donem()) });

        bordro.Refusals.Should().ContainSingle().Which.Message.Should().Contain(neden);
        (bordro.Statement, bordro.Input, bordro.Comparison).Should().Be((null, null, ComparisonState.NotCalculated));
    }

    [Fact]
    public void ButunEksikler_BirliktedeSoylenir()
    {
        var bordro = Hesap.Calculate(Kaynak() with { Employment = Donem() with { Wage = null, ExtraPayTotal = null, Insurance = null }, Settings = null });

        bordro.Refusals.Should().HaveCount(3, "ücret yokken ek kazancın bulunamaması ayrı bir eksik değildir");
    }

    /// <summary>Kanuni tutarları yayımlanmamış ay herkes için kapalıdır; kişinin eksikleri yerine yalnız bu söylenir.</summary>
    [Fact]
    public void KanuniTutariOlmayanAy_Hesaplanmaz()
    {
        var bordro = Hesap.Calculate(Kaynak() with { Employment = Donem() with { Month = new(2027, 1, 1), Wage = null } });

        bordro.Refusals.Should().ContainSingle().Which.Reason.Should().Be(BordroOrnegi.Hesap.RefuseMonth(new(2027, 1, 1))!.Reason);
    }

    [Fact]
    public void AydaIkiDonem_Hesaplanmaz() => Hesap.Calculate(Kaynak() with { IsSplitMonth = true })
        .Refusals.Should().ContainSingle().Which.Reason.Should().Be(RefusalReason.NotSupported);

    [Fact]
    public void IndirimsizKanunNumarasinda_FirmaAyariAranmaz()
    {
        var bordro = Hesap.Calculate(Kaynak() with { Employment = Donem() with { Incentive = InsuranceIncentives.None }, Settings = null });

        bordro.Input!.EmployerDiscount.Should().Be(EmployerDiscount.None);
    }

    /// <summary>Yıl içinde işe girenin önceki işverendeki matrahı bilinemez; sıfırdan başlatılır ama söylenir.</summary>
    [Fact]
    public void BuAyIseGiren_SifirdanBaslar_Uyarilir_YazilanMatrahiKullanilir()
    {
        var kaynak = Kaynak() with { History = Gecmis(new(2026, 11, 2)), Entered = MonthlyPayValues.Empty };
        var bordro = Hesap.Calculate(kaynak);
        (bordro.TaxBasesFrom, bordro.Input!.TaxBaseBefore).Should().Be((TaxBaseSource.StartedHere, 0m));
        bordro.Notices.Should().Equal(PayslipNotice.EarlierEmployerNotEntered);

        var yazilan = Hesap.Calculate(kaynak with { History = Gecmis(new(2026, 11, 2), Matrah) });
        (yazilan.TaxBasesFrom, yazilan.Input!.TaxBaseBefore).Should().Be((TaxBaseSource.Entered, 100_000m));
        yazilan.Notices.Should().BeEmpty();
    }

    [Fact]
    public void OncekiBordroVarken_YazilanMatrahKullanilmaz_VeSoylenir()
    {
        var onceki = Hesap.Calculate(Kaynak() with { Employment = Donem() with { Month = new(2026, 10, 1) }, History = Gecmis(new(2026, 10, 1)) });

        var bordro = Hesap.Calculate(Kaynak() with { History = Gecmis(new(2026, 10, 1), Matrah, new EarlierPayslip(7, onceki)) });

        (bordro.TaxBasesFrom, bordro.TaxBasesPayrollId).Should().Be((TaxBaseSource.EarlierPayroll, 7));
        (bordro.Input!.TaxBaseBefore, bordro.Input.MinimumWageTaxBaseBefore).Should().Be(
            (onceki.Statement!.CumulativeTaxBase, onceki.Statement.CumulativeMinimumWageTaxBase));
        bordro.Input.MinimumWageTaxBaseBefore.Should().BePositive();
        bordro.Notices.Should().Equal(PayslipNotice.EnteredTaxBasesNotUsed);
    }

    /// <summary>Tavanı aşan ek ödeme sonraki iki ayın primine de girer; o aylar yanlış hesaplanmaktansa hesaplanmaz.</summary>
    [Theory]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(8, false)]
    public void TavaniAsanAydanSonrakiIkiAy_Hesaplanmaz(int ay, bool reddedilir)
    {
        var asilan = new DateOnly(2026, ay, 1);
        var asan = Hesap.Calculate(Kaynak() with
        {
            Employment = Donem() with { Month = asilan }, Entered = Matrah with { Bonus = 900_000m },
            History = new([new EmploymentPeriod(asilan, null, 0, 0)], [], new Dictionary<DateOnly, MonthlyPayValues>()),
        });
        asan.Refusals.Should().ContainSingle().Which.Reason.Should().Be(RefusalReason.PremiumCeilingExceeded);

        var bordro = Hesap.Calculate(Kaynak() with { History = Gecmis(new(2025, 1, 6), Matrah, new EarlierPayslip(3, asan)) });

        bordro.Refusals.Should().HaveCount(reddedilir ? 1 : 0);
        bordro.Notices.Should().BeEmpty();
    }

    /// <summary>Ek ödemesi yazılmış ama onaylı hesabı olmayan ayda tavanın aşılıp aşılmadığı bilinmez; hesaplanan ay sorun değildir.</summary>
    [Theory]
    [InlineData(10, 1, false, true)]
    [InlineData(9, 1, false, true)]
    [InlineData(8, 1, false, false)]
    [InlineData(10, 0, false, false)]
    [InlineData(10, 1, true, false)]
    public void HesabiOlmayanAydakiEkOdeme_Soylenir(int ay, int ikramiye, bool hesapli, bool soylenir)
    {
        var onceki = new DateOnly(2026, ay, 1);
        var bordrosu = Hesap.Calculate(Kaynak() with { Employment = Donem() with { Month = onceki }, History = Gecmis(onceki) });
        var gecmis = new PayrollHistory(
            [new EmploymentPeriod(new(2025, 1, 6), null, 0, 0)], hesapli ? [new EarlierPayslip(3, bordrosu)] : [],
            new Dictionary<DateOnly, MonthlyPayValues> { [Kasim] = Matrah, [onceki] = new() { Bonus = ikramiye } });

        Hesap.Calculate(Kaynak() with { History = gecmis, Entered = MonthlyPayValues.Empty }).Notices
            .Contains(PayslipNotice.PremiumCarryUnknown).Should().Be(soylenir);
    }

    /// <summary>Elle yazılan matrah, o ayın sonradan onaylanan toplamıyla karşılaştırılır; kabul edilen kuruş farkı uyarmaz.</summary>
    [Theory]
    [InlineData("0", "0", false)]
    [InlineData("0.05", "0.05", false)]
    [InlineData("0.06", "0", true)]
    [InlineData("0", "0.06", true)]
    public void ElleYazilanMatrah_OncekiAyinToplaminaUymuyorsaEskimistir(string fark, string istisnaFarki, bool eskimis)
    {
        var onceki = Hesap.Calculate(Kaynak() with { Employment = Donem() with { Month = new(2026, 10, 1) }, History = Gecmis(new(2026, 10, 1)) });
        var yazilan = new MonthlyPayValues
        {
            TaxBaseBefore = onceki.Statement!.CumulativeTaxBase + Sayi(fark),
            MinimumWageTaxBaseBefore = onceki.Statement.CumulativeMinimumWageTaxBase + Sayi(istisnaFarki),
        };
        var bordro = Hesap.Calculate(Kaynak() with { History = Gecmis(new(2026, 10, 1), yazilan) });
        bordro.TaxBasesFrom.Should().Be(TaxBaseSource.Entered);
        Gecmis(new(2026, 10, 1)).HasOutdatedBases(bordro).Should().BeFalse("karşılaştırılacak onaylı ay yok");

        Gecmis(new(2026, 10, 1), null, new EarlierPayslip(7, onceki)).HasOutdatedBases(bordro).Should().Be(eskimis);

        static decimal Sayi(string metin) => decimal.Parse(metin, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void Icra_BugunkuKayittanOkunur_KapananDosyaGirmezAmaSoylenir()
    {
        var acik = Icra(new(2026, 11, 20));
        var sonraki = Icra(new(2026, 12, 1));
        var kapanan = Icra(new(2026, 5, 1));
        (kapanan.Status, kapanan.ClosedOn) = (GarnishmentStatus.Closed, new(2026, 12, 3));

        var bordro = Hesap.Calculate(Kaynak() with { Garnishments = [acik, sonraki, kapanan] });

        bordro.Input!.Garnishments.Should().ContainSingle();
        bordro.Statement!.GarnishmentTotal.Should().BePositive();
        bordro.Notices.Should().Equal(PayslipNotice.GarnishmentClosedSince);
    }

    [Fact]
    public void OncekiAydanBeriSurenIcra_NeKadarKesildigiBilinmedenHesaplanmaz()
    {
        var bordro = Hesap.Calculate(Kaynak() with { Garnishments = [Icra(new(2026, 9, 15))] });

        bordro.Refusals.Should().ContainSingle().Which.Message.Should().Contain("Eylül 2026").And.Contain("icra");
    }

    [Fact]
    public void Karsilastirma_YalnizYazilanKalemlereBakar()
    {
        var net = Hesap.Calculate(Kaynak()).Statement!.NetPay;

        ComparisonState Durum(decimal? yazilan) => Hesap.Calculate(Kaynak() with
        {
            External = yazilan is { } tutar ? new Dictionary<StatementLine, decimal> { [StatementLine.NetPay] = tutar } : new Dictionary<StatementLine, decimal>(),
        }).Comparison;

        Durum(null).Should().Be(ComparisonState.NotEntered);
        Durum(net + 0.05m).Should().Be(ComparisonState.Matches);
        Durum(net - 0.06m).Should().Be(ComparisonState.Differs);
        Durum(0m).Should().Be(ComparisonState.Differs, "sıfır yazılmış bir tutardır, boş değildir");
    }

    internal static PayslipSources Kaynak() => new()
    {
        Employment = Donem(), IsSplitMonth = false, Settings = Ayar(MealPayment.Cash, EmployerDiscount.General), Entered = Matrah,
        History = Gecmis(new(2025, 1, 6), Matrah), Garnishments = [], External = new Dictionary<StatementLine, decimal>(),
    };

    private static ClosedEmployment Donem() => new()
    {
        EmployeeId = 5, Month = Kasim, HiredOn = new(2025, 1, 6), LeftOn = null, TerminationReason = null, WorkType = WorkType.FullTime, Days = [],
        Totals = HesapOrnegi.BosAy, Wage = new(45_000m, WageBasis.Gross), Rates = [.. PayRates.Statutory(Kasim).All], ExtraPay = [], ExtraPayTotal = 0m, PayNotices = [],
        Insurance = InsuranceStatus.FullCoverage, Incentive = InsuranceIncentives.EmployerDiscount, Disability = DisabilityDegree.None,
        AppliesMinimumWageExemption = true,
    };

    private static PayrollHistory Gecmis(DateOnly giris, MonthlyPayValues? kasim = null, params EarlierPayslip[] onceki) =>
        new([new EmploymentPeriod(giris, null, 0, 0)], onceki, new Dictionary<DateOnly, MonthlyPayValues> { [Kasim] = kasim ?? MonthlyPayValues.Empty });

    private static PayrollSettings Ayar(MealPayment yemek, EmployerDiscount indirim) => new()
    {
        EffectiveFrom = new(2026, 1, 1), MealPayment = yemek, EmployerDiscount = indirim, UpdatedAtUtc = default, UpdatedByUserId = "k",
    };

    private static Garnishment Icra(DateOnly teblig) => new()
    {
        EmployeeId = 5, CreationRequestId = Guid.NewGuid(), CreatedAtUtc = default, CreatedByUserId = "k", ServedOn = teblig,
        DeductionType = DeductionType.Enforcement, DebtAmount = 50_000m, RateNumerator = 1, RateDenominator = 4, Status = GarnishmentStatus.Open, SortOrder = 1,
    };
}
