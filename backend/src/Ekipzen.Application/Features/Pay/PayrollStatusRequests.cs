using Ekipzen.Domain.Payroll.WorkPay;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Pay;

public sealed record ListPayrollStatusesQuery(int EmployeeId) : IRequest<PayrollStatusesDto>;

/// <param name="EmployeeId">Kaydın sahibi.</param>
/// <param name="EffectiveFrom">Ayın ilk günü ya da yeniden işe giriş günü. O günde kayıt varsa düzeltilir, yoksa eklenir.</param>
/// <param name="Version">Düzeltilen kaydın okunduğu andaki sürümü; yeni kayıtta boş.</param>
/// <param name="Values">O günden geçerli durum, bütün alanlarıyla.</param>
public sealed record SavePayrollStatusCommand(int EmployeeId, DateOnly EffectiveFrom, byte[]? Version, PayrollStatusValues Values)
    : IRequest;

/// <summary>Yanlış ayla girilen kaydı siler. O aylar bir önceki kayda döner.</summary>
/// <param name="EmployeeId">Kaydın sahibi.</param>
/// <param name="EffectiveFrom">Kaydın başladığı gün.</param>
/// <param name="Version">Kaydın okunduğu andaki sürümü.</param>
public sealed record DeletePayrollStatusCommand(int EmployeeId, DateOnly EffectiveFrom, byte[] Version) : IRequest;

/// <remarks>Mesajlar girilen değeri yinelemez. Hiçbir alan tek başına zorunlu değildir, bilinen kadarı kaydedilir.</remarks>
public sealed class SavePayrollStatusCommandValidator : AbstractValidator<SavePayrollStatusCommand>
{
    public SavePayrollStatusCommandValidator(TimeProvider clock)
    {
        RuleFor(x => x.EffectiveFrom).MustBeInPayRange(clock);
        RuleFor(x => x.Values)
            .NotNull()
            .Must(values => values?.IsEmpty() != true).WithMessage("En az bir alan seçilmeli.")
            .MustBePayrollStatus();
    }
}

internal static class PayrollStatusRules
{
    public static void MustBePayrollStatus<T>(this IRuleBuilder<T, PayrollStatusValues> rule) => rule.ChildRules(values =>
    {
        values.RuleFor(v => v.Insurance).IsInEnum().WithMessage("Sigortalılık durumu geçersiz.");
        values.RuleFor(v => v.Incentive)
            .Must(code => code is null || InsuranceIncentives.Contains(code))
            .WithMessage("Kanun numarası SGK'nın teşvik listesinden seçilmeli.");
        values.RuleFor(v => v.Disability).IsInEnum().WithMessage("Engellilik derecesi geçersiz.");
    });
}

public sealed class DeletePayrollStatusCommandValidator : AbstractValidator<DeletePayrollStatusCommand>
{
    public DeletePayrollStatusCommandValidator() => RuleFor(x => x.Version).NotEmpty();
}

public sealed class PayrollStatusHandler(IPayrollStatusStore statuses) :
    IRequestHandler<ListPayrollStatusesQuery, PayrollStatusesDto>,
    IRequestHandler<SavePayrollStatusCommand>,
    IRequestHandler<DeletePayrollStatusCommand>
{
    public Task<PayrollStatusesDto> Handle(ListPayrollStatusesQuery request, CancellationToken cancellationToken) =>
        statuses.ListAsync(request.EmployeeId, cancellationToken);

    public Task Handle(SavePayrollStatusCommand request, CancellationToken cancellationToken) => statuses.SaveAsync(
        request.EmployeeId, request.EffectiveFrom, request.Version, request.Values, cancellationToken);

    public Task Handle(DeletePayrollStatusCommand request, CancellationToken cancellationToken) =>
        statuses.DeleteAsync(request.EmployeeId, request.EffectiveFrom, request.Version, cancellationToken);
}
