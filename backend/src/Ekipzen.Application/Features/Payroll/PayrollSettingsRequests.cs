using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Payroll;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Payroll;

public sealed record ListPayrollSettingsQuery : IRequest<IReadOnlyList<PayrollSettingsDto>>;

/// <param name="EffectiveFrom">Ayın ilk günü. O ayda ayar varsa düzeltilir, yoksa eklenir.</param>
/// <param name="Version">Düzeltilen ayarın okunduğu andaki sürümü; yeni ayda boş.</param>
public sealed record SavePayrollSettingsCommand(
    DateOnly EffectiveFrom, byte[]? Version, MealPayment? MealPayment, EmployerDiscount? EmployerDiscount) : IRequest;

public sealed record DeletePayrollSettingsCommand(DateOnly EffectiveFrom, byte[] Version) : IRequest;

public sealed class SavePayrollSettingsCommandValidator : AbstractValidator<SavePayrollSettingsCommand>
{
    public SavePayrollSettingsCommandValidator()
    {
        RuleFor(x => x.EffectiveFrom).MustBeTimesheetMonth();
        RuleFor(x => x.MealPayment)
            .Must(payment => payment is Domain.Payroll.MealPayment.Cash or Domain.Payroll.MealPayment.Card)
            .WithMessage("Yemek yardımının nakit mi kartla mı ödendiği seçilmeli.");
        RuleFor(x => x.EmployerDiscount)
            .NotNull().WithMessage("İşveren indirimi seçilmeli.")
            .IsInEnum().WithMessage("İşveren indirimi seçilmeli.");
    }
}

public sealed class DeletePayrollSettingsCommandValidator : AbstractValidator<DeletePayrollSettingsCommand>
{
    public DeletePayrollSettingsCommandValidator() => RuleFor(x => x.Version).NotEmpty();
}

public sealed class PayrollSettingsHandler(IPayrollSettingsStore settings) :
    IRequestHandler<ListPayrollSettingsQuery, IReadOnlyList<PayrollSettingsDto>>,
    IRequestHandler<SavePayrollSettingsCommand>,
    IRequestHandler<DeletePayrollSettingsCommand>
{
    public Task<IReadOnlyList<PayrollSettingsDto>> Handle(ListPayrollSettingsQuery request, CancellationToken cancellationToken) =>
        settings.ListAsync(cancellationToken);

    public Task Handle(SavePayrollSettingsCommand request, CancellationToken cancellationToken) => settings.SaveAsync(
        request.EffectiveFrom, request.Version, request.MealPayment!.Value, request.EmployerDiscount!.Value, cancellationToken);

    public Task Handle(DeletePayrollSettingsCommand request, CancellationToken cancellationToken) =>
        settings.DeleteAsync(request.EffectiveFrom, request.Version, cancellationToken);
}
