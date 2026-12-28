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
        [.. Unsupported(input), .. Invalid(input, period), .. Meal(input, period), .. Garnishment(input)];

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
            RefusalReason.PremiumCeilingExceeded,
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

    private static IEnumerable<PayrollRefusal> Unsupported(PayrollInput input) =>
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
            input.PremiumDays == 0 && HasPaymentBesidesWage(input),
            RefusalReason.NotSupported,
            "Prim günü olmayan ayda ödeme var. Prim önceki aylara bağlandığı için bu bordro hesaplanmıyor."),
    ];

    private static IEnumerable<PayrollRefusal> Invalid(PayrollInput input, StatutoryPeriod period) =>
    [
        .. When(!HasKnownChoices(input), RefusalReason.InvalidInput, "Seçimlerden biri geçersiz."),
        .. When(!HasValidAmounts(input), RefusalReason.InvalidInput, "Tutarlar eksi olamaz, en çok iki ondalıklı olmalı."),
        .. When(
            input.PremiumDays is < 0 or > PayrollCalculator.FullMonthDays,
            RefusalReason.InvalidInput,
            "Prim günü 0 ile 30 arasında olmalı."),
        .. When(input.WorkedDays is < 0 or > 31, RefusalReason.InvalidInput, "Çalışılan gün geçersiz."),
        .. When(
            input.MinimumWageTaxBaseBefore > (input.Month.Month - 1) * Levies.MinimumWageTaxBase(period),
            RefusalReason.InvalidInput,
            "Asgari ücretin önceki aylardan gelen matrahı, yılın önceki aylarının toplamını aşıyor. Yılbaşında sıfırlanmalı."),
    ];

    private static IEnumerable<PayrollRefusal> Meal(PayrollInput input, StatutoryPeriod period) =>
    [
        .. When(
            input.MealDays < 0 || input.MealDays > Math.Max(input.PremiumDays, 0) || (input.MealDays == 0 && input.MealAllowance > 0m),
            RefusalReason.InvalidInput,
            "Yemek günü eksik ya da prim gününden çok."),
        .. When(
            input.MealAllowance > 0m && input.MealPayment == MealPayment.Unspecified,
            RefusalReason.InvalidInput,
            "Yemek yardımının nakit mi kartla mı ödendiği seçilmemiş."),
        .. When(
            input.MealAllowance > 0m && period.DailyMealPremiumExemption is null,
            RefusalReason.NotSupported,
            "Yemek yardımının primden istisna tutarı bu ay içinde değişti; yemek yardımı olan bordro hesaplanmıyor."),
        .. When(
            input is { Basis: WageBasis.Gross, MealPayment: MealPayment.Card } && ExceedsMealExemption(input, period),
            RefusalReason.NotSupported,
            "Yemek kartı istisna sınırını aşıyor. Aşan kısım net ödenmiş ücret sayıldığı için brüt ücretle birlikte hesaplanmıyor. Kart tutarı KDV hariç yazılmalı."),
    ];

    /// <summary>Yalnız bu ay kesilecek dosyalara bakar; kapanan ya da durdurulan bir kayıt bordroyu engellemez.</summary>
    private static IEnumerable<PayrollRefusal> Garnishment(PayrollInput input)
    {
        var open = GarnishmentDeductions.ClaimsOf(input)
            .Where(claim => claim.Status == GarnishmentStatus.Open)
            .ToLookup(claim => claim.Type == DeductionType.Alimony);
        return
        [
            .. When(
                open[false].Any(claim => claim.HasRate && claim.MonthlyAmount is not null),
                RefusalReason.NotSupported,
                "Bir icra dosyasında hem oran hem aylık tutar var. İkisi birlikte yalnız nafakada hesaplanır."),
            .. When(
                open[true].Any(claim => claim.HasRate != claim.DebtAmount.HasValue),
                RefusalReason.NotSupported,
                "Bir nafaka dosyasında oran ile borçtan yalnız biri yazılmış. Süren nafaka aylık tutarla, birikmiş nafaka borç ve oranla yazılır."),
        ];
    }

    /// <summary>Primin ve verginin günlük sınırı ay içinde farklıysa küçüğüne bakılır.</summary>
    private static bool ExceedsMealExemption(PayrollInput input, StatutoryPeriod period) =>
        period is { DailyMealPremiumExemption: { } premiumLimit, Tax.DailyMealExemption: var taxLimit }
        && input.MealAllowance > input.MealDays * Math.Min(premiumLimit, taxLimit);

    private static bool HasKnownChoices(PayrollInput input) =>
        input.Month.Day == 1
        && Enum.IsDefined(input.Profile)
        && Enum.IsDefined(input.Basis)
        && Enum.IsDefined(input.MealPayment)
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
        return ExtraWork(input).All(quantity => quantity >= 0m) && amounts.All(amount => amount >= 0m && Kurus.Round(amount) == amount);
    }

    private static bool HasPaymentBesidesWage(PayrollInput input) =>
        ExtraWork(input).Sum() + input.Bonus + input.TransportAllowance + input.OtherEarnings + input.MealAllowance > 0m;

    /// <summary>Aylık ücretin dışındaki çalışmanın saat ve günleri.</summary>
    private static decimal[] ExtraWork(PayrollInput input) =>
        [input.OvertimeHours, input.ExtraHours, input.RestDayWorkDays, input.HolidayWorkDays];

    private static IEnumerable<PayrollRefusal> When(bool refused, RefusalReason reason, string message) =>
        refused ? [new PayrollRefusal(reason, message)] : [];
}
