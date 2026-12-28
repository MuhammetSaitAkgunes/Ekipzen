using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Tests.Unit.EkKazanc;

/// <summary>Kasım 2026, tam ay, haftada 45 saat. Tutarlar uydurmadır.</summary>
internal static class HesapOrnegi
{
    public const int Kisi = 5;

    public static readonly DateOnly Kasim = new(2026, 11, 1);

    public static readonly WageTerms Ucret = new(45_000m, WageBasis.Gross);

    public static readonly TimesheetTotals BosAy = new()
    {
        PremiumDays = 30, WorkedDays = 21, MealDays = 21, MealDaysEntered = false, WeeklyRestDays = 9, OffDays = 0, HolidayDays = 0,
        AnnualLeaveDays = 0, OtherPaidLeaveDays = 0, MissingDays = 0, MissingByReason = [], OvertimeMinutes = 0, ExtraHoursMinutes = 0,
        RestDayWorkDays = 0, RestDayWorkMinutes = 0, HolidayWorkDays = 0, HolidayWorkHalfDays = 0, HolidayWorkMinutes = 0,
        RestWorkExcessMinutes = 0, WeeklyMinutes = 45 * 60, IsPartTime = false,
    };

    public static PayRule Kural(DateOnly ay, int? kisi, params (PayItem Kalem, decimal Deger)[] kalemler) => new()
    {
        EmployeeId = kisi, EffectiveFrom = ay, Values = kalemler.ToDictionary(k => k.Kalem, k => k.Deger),
        CreatedAtUtc = DateTime.UnixEpoch, CreatedByUserId = "deneme",
    };

    /// <summary>Hiç ayrılmamış kişinin değerleri.</summary>
    public static PayRates Oranlar(params PayRule[] kurallar) => Oranlar(Kasim, kurallar);

    public static PayRates Oranlar(DateOnly ay, params PayRule[] kurallar) =>
        Oranlar(ay, [new EmploymentPeriod(new(2020, 1, 6), null, 0, 0)], kurallar);

    /// <summary>Ayın son döneminde geçerli değerler.</summary>
    public static PayRates Oranlar(DateOnly ay, EmploymentPeriod[] donemler, params PayRule[] kurallar) =>
        PayRates.OfEmployee(kurallar, Kisi, donemler, PayTerms.Current(donemler, ay), ay);
}
