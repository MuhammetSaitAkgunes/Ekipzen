using Ekipzen.Domain.Payroll.WorkPay;
using FluentValidation;

namespace Ekipzen.Application.Features.Pay;

internal static class PayMonth
{
    private const int YearsAhead = 2;

    /// <summary>Firmanın kuralı ay başından geçerlidir: ay ortasında değişen oranla bir ay iki ayrı hesap isterdi.</summary>
    public static void MustBePayMonth<T>(this IRuleBuilder<T, DateOnly> rule, TimeProvider clock) => rule
        .Must(month => month.Day == 1).WithMessage("Geçerlilik ayın ilk gününden başlar.")
        .MustBeInPayRange(clock);

    public static IRuleBuilderOptions<T, DateOnly> MustBeInPayRange<T>(this IRuleBuilder<T, DateOnly> rule, TimeProvider clock) => rule
        .Must(month => month >= PayItemCatalog.FirstMonth && month.Year <= clock.GetUtcNow().Year + YearsAhead)
        .WithMessage("Geçerli olduğu ay çok eski ya da çok ileride.");
}
