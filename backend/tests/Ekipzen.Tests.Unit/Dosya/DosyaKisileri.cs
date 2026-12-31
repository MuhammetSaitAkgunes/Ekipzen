using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Tests.Unit.Dosya;

/// <summary>Dosya testlerinin kişileri. Adlar uydurmadır; TC numaraları ve IBAN sağlaması tutan, kimsenin olmayan sayılardır.</summary>
internal static class DosyaKisileri
{
    public const string FirmaAdi = "Örnek Gıda A.Ş.";

    public static readonly TimesheetMonth Kasim = new(2026, 11);

    public static readonly EmployeeCard Ayse = new()
    {
        FirstName = "Ayşe",
        LastName = "Yılmaz",
        NationalId = "11111111110",
        BirthDate = new DateOnly(1990, 5, 17),
        Gender = Gender.Female,
        EducationLevel = EducationLevel.College,
        Phone = "0555 000 00 00",
        Email = "ayse@ornek.test",
        Address = "Deneme Mah. 1. Sok. No: 2, İzmit",
        HireDate = new DateOnly(2026, 11, 2),
        JobTitle = "Muhasebe elemanı",
        OccupationCode = "3313.03",
        ContractType = ContractType.Indefinite,
        WorkType = WorkType.FullTime,
        Iban = "TR330006100519786457841326",
        BankName = "Örnek Banka",
        BankBranch = "0123",
        BankAccountNumber = "00123456",
        InsuranceNumber = "11111111110",
    };

    public static readonly PayrollStatusValues Olagan =
        new(InsuranceStatus.FullCoverage, "05510", DisabilityDegree.None, AppliesMinimumWageExemption: true);

    public static EmployeeFileRow PersonelSatiri(EmployeeCard? kart = null) => new()
    {
        EmployeeId = 1, Card = kart ?? Ayse, Wage = new WageTerms(35_300m, WageBasis.Net), Status = Olagan,
    };

    /// <summary>Hafta içi çalışılan ay: cumartesi verilen türde, pazar hafta tatili. Yazılan günler bunun yerine geçer.</summary>
    public static TimesheetFileRow PuantajSatiri(
        TimesheetMonth ay, EmployeeCard? kart = null, Func<TimesheetTotals, TimesheetTotals>? toplam = null, params TimesheetDay[] gunler)
    {
        var kisi = kart ?? Ayse with { HireDate = new DateOnly(2025, 1, 6) };
        var hepsi = ay.Days.Select(gun => gunler.FirstOrDefault(g => g.Date == gun) ?? new TimesheetDay(gun, Olagani(gun, kisi))).ToList();
        var toplamlar = Topla(hepsi, ay);
        return new TimesheetFileRow
        {
            EmployeeId = 1, Card = kisi, Days = hepsi, Totals = toplam?.Invoke(toplamlar) ?? toplamlar, ExtraPay = [],
            Wage = new WageTerms(35_300m, WageBasis.Net), Status = Olagan,
        };
    }

    public static TimesheetDay Eksik(int gun, string neden) => new(
        new DateOnly(2026, 11, gun), TimesheetDayKind.Missing,
        Reason: MissingReasonCatalog.Find(neden) ?? MissingReasonCatalog.Of(LeaveCatalog.Find(neden)!));

    private static TimesheetDayKind Olagani(DateOnly gun, EmployeeCard kisi) =>
        gun < kisi.HireDate || gun > kisi.TerminationDate ? TimesheetDayKind.OutsideEmployment
        : gun.DayOfWeek == DayOfWeek.Sunday ? TimesheetDayKind.WeeklyRest
        : gun.DayOfWeek == DayOfWeek.Saturday ? TimesheetDayKind.Off
        : TimesheetDayKind.Work;

    private static TimesheetTotals Topla(List<TimesheetDay> gunler, TimesheetMonth ay)
    {
        int Say(params TimesheetDayKind[] turler) => gunler.Count(g => turler.Contains(g.Kind));
        var (eksik, disarida) = (Say(TimesheetDayKind.Missing), Say(TimesheetDayKind.OutsideEmployment));
        return new TimesheetTotals
        {
            PremiumDays = eksik + disarida == 0 ? 30 : Math.Min(30, ay.Length - eksik - disarida),
            WorkedDays = Say(TimesheetDayKind.Work, TimesheetDayKind.HalfHoliday),
            MealDays = 0,
            MealDaysEntered = true,
            WeeklyRestDays = Say(TimesheetDayKind.WeeklyRest),
            OffDays = Say(TimesheetDayKind.Off),
            HolidayDays = Say(TimesheetDayKind.Holiday),
            AnnualLeaveDays = Say(TimesheetDayKind.AnnualLeave),
            OtherPaidLeaveDays = Say(TimesheetDayKind.PaidLeave),
            MissingDays = eksik,
            MissingByReason = [.. gunler.Where(g => g.Kind == TimesheetDayKind.Missing).GroupBy(g => g.Reason)
                .Select(g => new MissingDaysByReason(g.Key, g.Count()))],
            OvertimeMinutes = 0,
            ExtraHoursMinutes = 0,
            RestDayWorkDays = 0,
            RestDayWorkMinutes = 0,
            HolidayWorkDays = 0,
            HolidayWorkHalfDays = 0,
            HolidayWorkMinutes = 0,
            RestWorkExcessMinutes = 0,
            WeeklyMinutes = 2700,
            IsPartTime = false,
        };
    }
}
