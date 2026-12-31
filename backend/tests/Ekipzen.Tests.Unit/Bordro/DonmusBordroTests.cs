using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Infrastructure.Payroll;
using Ekipzen.Infrastructure.Personnel;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ekipzen.Tests.Unit.Bordro;

public sealed class DonmusBordroTests
{
    private static readonly PayrollInput Girdi = BordroOrnegi.Girdi(45_000m) with
    {
        Rates = PayRates.Statutory(new(2026, 11, 1)), OvertimeHours = 2m, Bonus = 1_000m, MealAllowance = 6_000m,
        MealPayment = MealPayment.Card, MealDays = 20, WorkedDays = 21, OtherDeductions = 100m,
        Garnishments =
        [
            new GarnishmentClaim
            {
                GarnishmentId = 9, Type = DeductionType.Enforcement, Status = GarnishmentStatus.Open, ServedOn = new(2026, 11, 3), SortOrder = 1,
                RateNumerator = 1, RateDenominator = 4, DebtAmount = 5_000m, PaidTowardDebt = 10m,
            },
        ],
    };

    /// <summary>
    /// Onaylanan bordrolar bu biçimle durur ve bir daha yazılmaz; çalışan da onları okur. Bu test kırıldıysa eski bordrolar
    /// okunamıyor olabilir: alan silmeyin ve adını değiştirmeyin, yeni alanı boş olabilir ekleyin, testteki metni ancak o zaman
    /// genişletin.
    /// </summary>
    [Fact]
    public void DonmusBordronunBicimi_Degismez()
    {
        const string Metin =
            """{"EmployeeId":5,"Month":"2026-11-01","HiredOn":"2025-01-06","LeftOn":"2026-11-29","Input":{"Month":"2026-11-01","Profile":"Standard","MonthlyWage":45000,"Basis":"Gross","PremiumDays":30,"Rates":[{"Item":"Overtime","Value":1.5,"Source":"Law"},{"Item":"ExtraHours","Value":1.25,"Source":"Law"},{"Item":"RestDayWork","Value":1.5,"Source":"Law"},{"Item":"HolidayWork","Value":1,"Source":"Law"},{"Item":"MonthlyHours","Value":225,"Source":"Law"}],"OvertimeHours":2,"ExtraHours":0,"RestDayWorkDays":0,"HolidayWorkDays":0,"Bonus":1000,"TransportAllowance":0,"OtherEarnings":0,"MealAllowance":6000,"MealPayment":"Card","MealDays":20,"WorkedDays":21,"Disability":"None","EmployerDiscount":"None","AppliesMinimumWageExemption":true,"TaxBaseBefore":0,"MinimumWageTaxBaseBefore":0,"Garnishments":[{"GarnishmentId":9,"Type":"Enforcement","Status":"Open","ServedOn":"2026-11-03","SortOrder":1,"RateNumerator":1,"RateDenominator":4,"MonthlyAmount":null,"DebtAmount":5000,"PaidTowardDebt":10}],"OtherDeductions":100},"Statement":{"Earnings":{"Wage":45000,"Overtime":600.0,"Bonus":1000,"Meal":6000},"PremiumExemptMeal":6000,"PremiumBase":46600.00,"EmployeePremium":6524.00,"EmployeeUnemployment":466.00,"TaxExemptMeal":6000,"DisabilityDeduction":0,"TaxBase":39610.00,"CumulativeTaxBase":39610.00,"CalculatedIncomeTax":5941.50,"IncomeTaxExemption":4211.33,"CumulativeMinimumWageTaxBase":28075.50,"CalculatedStampTax":353.69,"StampTax":103.00,"NetPay":43776.83,"Garnishments":[{"GarnishmentId":9,"State":"Deducted","CurrentAlimony":0,"TowardDebt":4990}],"OtherDeductions":100,"EmployerPremiumBeforeDiscount":10135.50,"EmployerPremiumDiscount":0.00,"EmployerUnemployment":932.00,"Warnings":[]},"Refusals":[{"Reason":"InvalidInput","Message":"\u00D6rnek neden"}],"Notices":["GarnishmentClosedSince"],"TaxBasesFrom":"EarlierPayroll","TaxBasesPayrollId":3,"External":{"NetPay":1.5}}""";

        PayrollRecordMapper.Serialize(Bordro()).Should().Be(Metin);
        PayrollRecordMapper.Deserialize<Payslip>(Metin).Should().BeEquivalentTo(Bordro(), o => o.WithStrictOrdering());
    }

    [Fact]
    public void GirdilerinBicimi_Degismez()
    {
        var girdi = new MonthlyPayValues { Bonus = 1m, TransportAllowance = 2m, OtherEarnings = 3m, OtherDeductions = 4m, TaxBaseBefore = 5m, MinimumWageTaxBaseBefore = 6m, TaxBasesFromStatement = true, PaidDebts = [new(7, 8m)] };
        const string Metin =
            """{"Bonus":1,"TransportAllowance":2,"OtherEarnings":3,"OtherDeductions":4,"TaxBaseBefore":5,"MinimumWageTaxBaseBefore":6,"TaxBasesFromStatement":true,"PaidDebts":[{"GarnishmentId":7,"Amount":8}]}""";

        PayrollRecordMapper.Serialize(girdi).Should().Be(Metin);
        PayrollRecordMapper.Deserialize<MonthlyPayValues>(Metin).SameAs(girdi).Should().BeTrue();
        PayrollRecordMapper.Deserialize<MonthlyPayValues>(Metin.Replace("\"TaxBasesFromStatement\":true,", string.Empty))
            .SameAs(girdi with { TaxBasesFromStatement = false }).Should().BeTrue("alan eklenmeden yazılmış girdi elle yazılmıştır");
    }

    /// <summary>Başka bir kişinin, dönemin ya da ayın kaydı satırına konmuşsa açılmaz.</summary>
    [Theory]
    [InlineData(5, "2025-01-06", 11, true)]
    [InlineData(6, "2025-01-06", 11, false)]
    [InlineData(5, "2025-01-07", 11, false)]
    [InlineData(5, "2025-01-06", 10, false)]
    public void DonmusKayit_YalnizKendiSatirindaAcilir(int personel, string giris, int ay, bool acilir)
    {
        var kayitlar = new PayrollRecordMapper(
            new PersonalDataProtector(new EphemeralDataProtectionProvider(), new Firma()), NullLogger<PayrollRecordMapper>.Instance);
        var satir = new ApprovedPayslip
        {
            EmployeeId = personel, HiredOn = DateOnly.Parse(giris), IsCalculated = true, RecordProtected = kayitlar.Protect(Bordro()),
        };

        var oku = FluentActions.Invoking(() => kayitlar.Read(satir, new(2026, ay, 1)));

        if (acilir)
        {
            oku().EmployeeId.Should().Be(5);
        }
        else
        {
            oku.Should().Throw<ConflictException>().Which.Code.Should().Be(ErrorCodes.PayrollUnreadable);
        }
    }

    [Fact]
    public void Kayitlar_MetneCevrilinceTutarYazmaz()
    {
        var bordro = Bordro();
        object[] kayitlar =
        [
            bordro, bordro.Compare()[0], new EarlierPayslip(3, bordro), new BroughtForward(45m, 45m, TaxBaseSource.Entered, 3),
            new MonthlyPayValues { Bonus = 45m }, new PaidDebt(3, 45m), KisiBordrosuTests.Kaynak(), new PayrollDraftRow("Ayşe", "Yılmaz", bordro),
            new PayrollDraft(3, [new("Ayşe", "Yılmaz", bordro)]), new ApprovePayrollCommand(new(2026, 11, 1), default, "45", true),
        ];

        kayitlar.Select(k => k.ToString()).Should().OnlyContain(m => !m!.Contains("45") && !m.Contains("Ayşe"));
    }

    private static Payslip Bordro() => new()
    {
        EmployeeId = 5, Month = new(2026, 11, 1), HiredOn = new(2025, 1, 6), LeftOn = new(2026, 11, 29), Input = Girdi,
        Statement = BordroOrnegi.Hesapla(Girdi), Refusals = [new(RefusalReason.InvalidInput, "Örnek neden")],
        Notices = [PayslipNotice.GarnishmentClosedSince], TaxBasesFrom = TaxBaseSource.EarlierPayroll, TaxBasesPayrollId = 3,
        External = new Dictionary<StatementLine, decimal> { [StatementLine.NetPay] = 1.5m },
    };

    private sealed class Firma : ICurrentTenant
    {
        public int Id => 1;
    }
}
