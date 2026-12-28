using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Pay;

/// <param name="EmployeeId">Ücretin sahibi.</param>
/// <param name="EffectiveFrom">Ayın ilk günü ya da yeniden işe giriş günü. O günde ücret varsa düzeltilir, yoksa eklenir.</param>
/// <param name="Version">Düzeltilen ücretin okunduğu andaki sürümü; yeni ücrette boş.</param>
/// <param name="Amount">Tam ayın ücreti.</param>
/// <param name="Basis">Net mi brüt mü kararlaştırıldığı.</param>
public sealed record SaveWageCommand(int EmployeeId, DateOnly EffectiveFrom, byte[]? Version, decimal? Amount, WageBasis? Basis)
    : IRequest
{
    public override string ToString() => nameof(SaveWageCommand);
}

/// <remarks>
/// Mesajlar girilen değeri yinelemez. Asgari ücretin altı burada reddedilmez: kısmi süreli çalışanda olağandır, geçmiş
/// yılların asgari ücreti de kayıtlı değildir. Bordro kendi ayında denetler.
/// </remarks>
public sealed class SaveWageCommandValidator : AbstractValidator<SaveWageCommand>
{
    /// <summary>Netten brüte hesap anlamsız büyük tutarda bitmez; ayda on milyonu aşan ücret yazım hatasıdır.</summary>
    public const decimal MaximumAmount = 9_999_999.99m;

    public SaveWageCommandValidator(TimeProvider clock)
    {
        RuleFor(x => x.EffectiveFrom).MustBeInPayRange(clock);
        RuleFor(x => x.Amount)
            .NotNull().WithMessage("Ücret yazılmalı.")
            .Must(amount => amount is null || (amount > 0m && amount <= MaximumAmount && decimal.Round(amount.Value, 2) == amount))
            .WithMessage("Ücret sıfırdan büyük, on milyon liradan küçük ve en çok iki ondalıklı olmalı.");
        RuleFor(x => x.Basis)
            .NotNull().WithMessage("Ücretin net mi brüt mü olduğu seçilmeli.")
            .IsInEnum().WithMessage("Ücretin net mi brüt mü olduğu seçilmeli.");
    }
}

public sealed class SaveWageCommandHandler(IWageStore wages) : IRequestHandler<SaveWageCommand>
{
    public Task Handle(SaveWageCommand request, CancellationToken cancellationToken) => wages.SaveAsync(
        request.EmployeeId, request.EffectiveFrom, request.Version, new WageTerms(request.Amount!.Value, request.Basis!.Value),
        cancellationToken);
}
