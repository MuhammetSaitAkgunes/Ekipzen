using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll.Statutory;

namespace Ekipzen.Domain.Payroll;

/// <summary>Bordronun neden hesaplanamayacağı. Mesajlar tutar yazmaz.</summary>
internal static class PayrollRules
{
    public static PayrollRefusal MonthNotConfirmed(StatutoryPeriod? period) => new(
        RefusalReason.MonthNotConfirmed,
        period is null
            ? "Bu ayın kanuni tutarları kayıtlı değil."
            : $"Bu ayın kanuni tutarları kesinleşmedi. Beklenen: {string.Join("; ", period.Awaiting)}.");

    /// <summary>Hesaptan önce, yalnız girdiye bakarak.</summary>
    public static IReadOnlyList<PayrollRefusal> Check(PayrollInput input, StatutoryPeriod period) =>
        [.. Unsupported(input, period), .. Invalid(input)];

    /// <summary>Brüt kazanç bulunduktan sonra.</summary>
    public static IReadOnlyList<PayrollRefusal> Check(
        Earnings earnings,
        Levies levies,
        PayrollInput input,
        StatutoryPeriod period) =>
    [
        .. When(
            earnings[EarningKind.Wage] < Kurus.Round(period.MonthlyMinimumWage * input.PremiumDays / PayrollCalculator.FullMonthDays),
            RefusalReason.InvalidInput,
            "Ücret asgari ücretin altında kalıyor."),
        .. When(
            earnings.Total - levies.PremiumExemptMeal > Levies.Ceiling(input, period)
                && earnings.BeyondWage > levies.PremiumExemptMeal,
            RefusalReason.NotSupported,
            "Ek ödemeler prim tavanını aşıyor. Aşan kısım sonraki iki ayın primine devrettiği için bu bordro hesaplanmıyor."),
    ];

    public static IReadOnlyList<PayrollWarning> Warnings(PayrollInput input) => input switch
    {
        { MealAllowance: 0m } => [],
        { WorkedDays: null } => [PayrollWarning.WorkedDaysMissing],
        _ => input.MealDays > input.WorkedDays ? [PayrollWarning.MealDaysExceedWorkedDays] : [],
    };

    public static PayrollRefusal DeductionsExceedNet { get; } =
        new(RefusalReason.InvalidInput, "Kesintiler net ücreti aşıyor.");

    private static IEnumerable<PayrollRefusal> Unsupported(PayrollInput input, StatutoryPeriod period) =>
    [
        .. When(
            input.Profile == WorkerProfile.Unspecified,
            RefusalReason.InvalidInput,
            "Çalışanın sigorta ve vergi durumu seçilmemiş."),
        .. When(
            input.Profile > WorkerProfile.Standard && Enum.IsDefined(input.Profile),
            RefusalReason.NotSupported,
            "Çalışanın durumu desteklenmiyor. Yalnız yurt içi özel sektördeki standart 4/a çalışanı hesaplanır."),
        .. When(
            input.MealAllowance > 0m && period.DailyMealPremiumExemption is null,
            RefusalReason.NotSupported,
            "Yemek yardımının primden istisna tutarı bu ay içinde değişti; yemek yardımı olan bordro hesaplanmıyor."),
        .. When(
            input.Garnishments.Any(claim => claim.Type != DeductionType.Alimony && claim.HasRate && claim.MonthlyAmount is not null),
            RefusalReason.NotSupported,
            "Bir icra dosyasında hem oran hem aylık tutar var. İkisi birlikte yalnız nafakada hesaplanır."),
    ];

    private static IEnumerable<PayrollRefusal> Invalid(PayrollInput input) =>
    [
        .. When(!HasKnownChoices(input), RefusalReason.InvalidInput, "Seçimlerden biri geçersiz."),
        .. When(!HasValidAmounts(input), RefusalReason.InvalidInput, "Tutarlar eksi olamaz, en çok iki ondalıklı olmalı."),
        .. When(
            input.PremiumDays is < 0 or > PayrollCalculator.FullMonthDays,
            RefusalReason.InvalidInput,
            "Prim günü 0 ile 30 arasında olmalı."),
        .. When(
            input.MealDays < 0 || input.MealDays > Math.Max(input.PremiumDays, 0) || (input.MealDays == 0 && input.MealAllowance > 0m),
            RefusalReason.InvalidInput,
            "Yemek günü eksik ya da prim gününden çok."),
        .. When(input.WorkedDays is < 0 or > 31, RefusalReason.InvalidInput, "Çalışılan gün geçersiz."),
        .. When(
            input.PremiumDays == 0 && HasPaymentBesidesWage(input),
            RefusalReason.NotSupported,
            "Prim günü olmayan ayda ödeme var. Prim önceki aylara bağlandığı için bu bordro hesaplanmıyor."),
    ];

    private static bool HasKnownChoices(PayrollInput input) =>
        input.Month.Day == 1
        && Enum.IsDefined(input.Profile)
        && Enum.IsDefined(input.Basis)
        && Enum.IsDefined(input.Disability)
        && Enum.IsDefined(input.EmployerDiscount);

    private static bool HasValidAmounts(PayrollInput input)
    {
        decimal[] amounts =
        [
            input.MonthlyWage, input.Bonus, input.TransportAllowance, input.OtherEarnings, input.MealAllowance,
            input.TaxBaseBefore, input.MinimumWageTaxBaseBefore, input.OtherDeductions,
            .. input.Garnishments.Select(claim => claim.PaidTowardDebt),
        ];
        return input.OvertimeHours >= 0m && amounts.All(amount => amount >= 0m && Kurus.Round(amount) == amount);
    }

    private static bool HasPaymentBesidesWage(PayrollInput input) =>
        input.OvertimeHours + input.Bonus + input.TransportAllowance + input.OtherEarnings + input.MealAllowance > 0m;

    private static IEnumerable<PayrollRefusal> When(bool refused, RefusalReason reason, string message) =>
        refused ? [new PayrollRefusal(reason, message)] : [];
}
