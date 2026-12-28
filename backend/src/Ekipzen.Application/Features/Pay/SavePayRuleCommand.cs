using System.Globalization;
using Ekipzen.Domain.Payroll.WorkPay;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Pay;

/// <param name="EmployeeId">Boşsa firmanın kuralı yazılır.</param>
/// <param name="EffectiveFrom">Ayın ilk günü, kişide yeniden işe giriş günü de olabilir. O günde kural varsa düzeltilir, yoksa eklenir.</param>
/// <param name="Version">Düzeltilen kuralın okunduğu andaki sürümü; yeni kuralda boş.</param>
/// <param name="Values">Yalnız farklı olan kalemler. Boş liste, o aydan itibaren bir üstteki değerlere döner.</param>
public sealed record SavePayRuleCommand(
    int? EmployeeId, DateOnly EffectiveFrom, byte[]? Version, IReadOnlyList<PayRuleValue> Values) : IRequest;

/// <remarks>Değer hatalarının alan adı kalemin adıdır; ekran onu kutusunun altında gösterir.</remarks>
public sealed class SavePayRuleCommandValidator : AbstractValidator<SavePayRuleCommand>
{
    private const int Decimals = 2;

    private static readonly CultureInfo Turkish = new("tr-TR");

    public SavePayRuleCommandValidator(TimeProvider clock)
    {
        // Kişinin kuralı yeniden işe giriş gününden de başlayabilir; onu çalışma dönemlerini okuyan kayıt işlemi denetler.
        When(x => x.EmployeeId is null, () => RuleFor(x => x.EffectiveFrom).MustBePayMonth(clock))
            .Otherwise(() => RuleFor(x => x.EffectiveFrom).MustBeInPayRange(clock));
        RuleFor(x => x.Values)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(values => values.All(value => value is not null && Enum.IsDefined(value.Item))
                && values.DistinctBy(value => value.Item).Count() == values.Count)
            .WithMessage("Her kalem en çok bir kez yazılmalı.")
            .Custom((values, context) =>
            {
                foreach (var value in values)
                {
                    if (FindProblem(value, context.InstanceToValidate.EffectiveFrom) is { } problem)
                    {
                        context.AddFailure(value.Item.ToString(), problem);
                    }
                }
            });
    }

    /// <summary>Çalışanın hakkını kanunun altına düşüren değer kaydedilmez, nedeni ve dayanağı söylenir.</summary>
    private static string? FindProblem(PayRuleValue written, DateOnly month)
    {
        var item = PayItemCatalog.Of(written.Item);
        if (written.Value < item.Smallest || written.Value > item.Largest || decimal.Round(written.Value, Decimals) != written.Value)
        {
            return $"{item.Name}: {Text(item.Smallest)} ile {Text(item.Largest)} arasında, en çok iki ondalıklı bir değer yazın.";
        }

        return item.BrokenLaw(written.Value, month) is { } law
            ? $"{item.Name} {(item.Limit == LegalLimit.AtLeast ? "en az" : "en çok")} {Text(law.Value)} olabilir. Dayanak: {string.Join("; ", law.Sources.Select(source => source.Title))}."
            : null;
    }

    private static string Text(decimal value) => value.ToString("#,0.##", Turkish);
}

public sealed class SavePayRuleCommandHandler(IPayRuleStore rules) : IRequestHandler<SavePayRuleCommand>
{
    public Task Handle(SavePayRuleCommand request, CancellationToken cancellationToken) =>
        rules.SaveAsync(request.EmployeeId, request.EffectiveFrom, request.Version, request.Values, cancellationToken);
}
