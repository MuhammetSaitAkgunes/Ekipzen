using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Tests.Unit.EkKazanc;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Kapanis;

/// <summary>Donmuş kaydın biçimi ve kontrol listesinin kuralları.</summary>
public sealed class DonmusKayitTests
{
    /// <summary>
    /// Kapanan ayların kayıtları bu biçimle durur ve bir daha yazılmaz. Bu test kırıldıysa eski aylar okunamıyor olabilir: alan
    /// silmeyin ve adını değiştirmeyin, yeni alanı boş olabilir ekleyin, testteki metni ancak o zaman genişletin.
    /// </summary>
    [Fact]
    public void DonmusKaydinBicimi_Degismez()
    {
        const string Metin =
            """{"Days":[{"Date":"2026-10-28","Kind":"Missing","Holiday":{"Date":"2026-10-28","Name":"Cumhuriyet Bayram\u0131 arifesi","IsHalfDay":true},"Leave":"sick","Reason":"sick","WorkedMinutes":0}],"Totals":{"PremiumDays":29,"WorkedDays":21,"MealDays":null,"MealDaysEntered":false,"WeeklyRestDays":9,"OffDays":0,"HolidayDays":0,"AnnualLeaveDays":0,"OtherPaidLeaveDays":0,"MissingDays":1,"MissingByReason":[{"Reason":"sick","Days":1}],"OvertimeMinutes":60,"ExtraHoursMinutes":0,"RestDayWorkDays":0,"RestDayWorkMinutes":0,"HolidayWorkDays":0,"HolidayWorkHalfDays":0,"HolidayWorkMinutes":0,"RestWorkExcessMinutes":0,"WeeklyMinutes":2700,"IsPartTime":false},"Issues":[{"Kind":"DailyLimitExceeded","Date":"2026-10-06","EntryId":7}],"Employments":[{"EmployeeId":5,"Month":"2026-10-01","HiredOn":"2025-01-06","LeftOn":"2026-10-30","TerminationReason":"04","WorkType":"FullTime","Days":[],"Totals":{"PremiumDays":29,"WorkedDays":21,"MealDays":null,"MealDaysEntered":false,"WeeklyRestDays":9,"OffDays":0,"HolidayDays":0,"AnnualLeaveDays":0,"OtherPaidLeaveDays":0,"MissingDays":1,"MissingByReason":[{"Reason":"sick","Days":1}],"OvertimeMinutes":60,"ExtraHoursMinutes":0,"RestDayWorkDays":0,"RestDayWorkMinutes":0,"HolidayWorkDays":0,"HolidayWorkHalfDays":0,"HolidayWorkMinutes":0,"RestWorkExcessMinutes":0,"WeeklyMinutes":2700,"IsPartTime":false},"Wage":{"Amount":45000,"Basis":"Gross"},"Rates":[{"Item":"Overtime","Value":1.5,"Source":"Law"}],"ExtraPay":[{"Rate":{"Item":"Overtime","Value":1.5,"Source":"Law"},"Quantity":1,"Amount":300}],"ExtraPayTotal":300,"PayNotices":["RestWorkBeyondDay"],"Insurance":"FullCoverage","Incentive":"05510","Disability":"None","AppliesMinimumWageExemption":true}]}""";

        ClosedRecordMapper.Serialize(Kayit()).Should().Be(Metin);
        ClosedRecordMapper.Deserialize(Metin).Should().BeEquivalentTo(Kayit(), o => o.WithStrictOrdering());
    }

    /// <summary>Katalogdaki her tür ve neden donup geri okunur; ekrandan seçilemeyenler de.</summary>
    [Fact]
    public void ButunIzinTurleriVeNedenler_GeriOkunur()
    {
        TimesheetDay[] gunler =
        [
            .. LeaveCatalog.Types.Select(tur => new TimesheetDay(new(2026, 10, 1), TimesheetDayKind.Missing, null, tur, MissingReasonCatalog.Of(tur))),
            .. MissingReasonCatalog.Enterable.Select(neden => new TimesheetDay(new(2026, 10, 1), TimesheetDayKind.Missing, Reason: neden)),
        ];
        var kayit = Kayit() with { Days = gunler };

        ClosedRecordMapper.Deserialize(ClosedRecordMapper.Serialize(kayit)).Days.Should().Equal(gunler);
    }

    [Fact]
    public void ListeSatirlari_NeyinEngelledigiBellidir()
    {
        var eksik = Donem() with { Wage = null, Insurance = null, TerminationReason = null, PayNotices = [PayNotice.WageMissing, PayNotice.MealDaysUnknown] };
        var kisi = Kayit() with
        {
            Issues = [new(TimesheetIssueKind.YearlyOvertimeExceeded), new(TimesheetIssueKind.LeavePending, new DateOnly(2026, 10, 5))], Employments = [eksik],
        };

        ClosingItem.Of(kisi, []).Select(s => (s.Issue, s.Gap, s.Notice, s.IsBlocker)).Should().Equal(
            (TimesheetIssueKind.LeavePending, null, null, true),
            (TimesheetIssueKind.YearlyOvertimeExceeded, null, null, false),
            (null, ClosingGap.WageMissing, null, false),
            (null, ClosingGap.InsuranceMissing, null, false),
            (null, ClosingGap.TerminationReasonMissing, null, false),
            (null, null, PayNotice.MealDaysUnknown, false));
        ClosingItem.Of(kisi with { Issues = [] }, [new(Gap: ClosingGap.WageUnreadable)]).Select(s => s.Gap).Should().NotContain(
            ClosingGap.WageMissing, "açılamayan ücret girilmemiş sayılmaz").And.HaveElementAt(0, ClosingGap.WageUnreadable);
        ClosingItem.Of(Kayit() with { Issues = [], Employments = [Donem() with { LeftOn = null, TerminationReason = null, PayNotices = [] }] }, [])
            .Should().BeEmpty("süren çalışmada ayrılış nedeni aranmaz");
        Enum.GetValues<ClosingGap>().Where(g => new ClosingItem(Gap: g).IsBlocker).Should().Equal(
            ClosingGap.MonthNotFinished, ClosingGap.NobodyWorked, ClosingGap.WageUnreadable, ClosingGap.StatusUnreadable, ClosingGap.CardUnreadable);
    }

    /// <summary>Dönem ikiyse eksik hangisindeyse onun giriş günüyle söylenir; birinin açılamayan ücreti ötekinin eksiğini gizlemez.</summary>
    [Fact]
    public void IkiDonemde_EksikDoneminiSoyler()
    {
        DateOnly ilk = new(2025, 1, 6), ikinci = new(2026, 10, 12);
        var kisi = Kayit() with
        {
            Issues = [],
            Employments = [Donem() with { Wage = null, PayNotices = [] }, Donem() with { HiredOn = ikinci, LeftOn = null, Wage = null, PayNotices = [] }],
        };

        ClosingItem.Of(kisi, [new(Gap: ClosingGap.WageUnreadable, Date: ilk)]).Select(s => (s.Gap, s.Date)).Should().Equal(
            (ClosingGap.WageUnreadable, ilk), (ClosingGap.WageMissing, ikinci));
    }

    [Fact]
    public void DonmusKayitlar_MetneCevrilinceDegerYazmaz()
    {
        object[] kayitlar =
            [Kayit(), Donem(), new ClosedMonth(1, new(2026, 10), default, [Donem()]), new ClosedPersonRow(5, "Ayşe", "Yılmaz", Kayit()),
            new CloseMonthCommand(new(2026, 10, 1), Guid.Empty, "özet45")];

        kayitlar.Select(k => k.ToString()).Should().OnlyContain(m => !m!.Contains("45") && !m.Contains("sick") && !m.Contains("Ayşe"));
    }

    private static ClosedPerson Kayit()
    {
        var hastalik = LeaveCatalog.Find("sick")!;
        return new ClosedPerson(
            [new(new(2026, 10, 28), TimesheetDayKind.Missing, HolidayCalendar.Find(new(2026, 10, 28)), hastalik, MissingReasonCatalog.Of(hastalik))],
            Donem().Totals, [new(TimesheetIssueKind.DailyLimitExceeded, new(2026, 10, 6), 7)], [Donem()]);
    }

    private static ClosedEmployment Donem()
    {
        var mesai = new AppliedRate(PayItem.Overtime, 1.5m, PayRateSource.Law);
        return new ClosedEmployment
        {
            EmployeeId = 5, Month = new(2026, 10, 1), HiredOn = new(2025, 1, 6), LeftOn = new(2026, 10, 30), TerminationReason = "04",
            WorkType = WorkType.FullTime, Days = [],
            Totals = HesapOrnegi.BosAy with
            {
                PremiumDays = 29, MealDays = null, MissingDays = 1, OvertimeMinutes = 60,
                MissingByReason = [new(MissingReasonCatalog.Of(LeaveCatalog.Find("sick")!), 1)],
            },
            Wage = new(45_000m, WageBasis.Gross), Rates = [mesai], ExtraPay = [new(mesai, 1m, 300m)], ExtraPayTotal = 300m,
            PayNotices = [PayNotice.RestWorkBeyondDay], Insurance = InsuranceStatus.FullCoverage, Incentive = "05510",
            Disability = DisabilityDegree.None, AppliesMinimumWageExemption = true,
        };
    }
}
