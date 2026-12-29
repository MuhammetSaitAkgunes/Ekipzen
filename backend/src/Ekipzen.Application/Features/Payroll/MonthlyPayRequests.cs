using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Timesheets;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Payroll;

/// <param name="Version">Kayıt okunurken gelen değer; hiç yazılmamışsa boş.</param>
public sealed record SaveMonthlyEntryCommand(int EmployeeId, DateOnly Month, byte[]? Version, MonthlyPayValues Values) : IRequest
{
    public override string ToString() => nameof(SaveMonthlyEntryCommand);
}

/// <param name="Version">Kayıt okunurken gelen değer; hiç yazılmamışsa boş.</param>
/// <param name="Amounts">Yalnız bilinen kalemler.</param>
public sealed record SaveExternalStatementCommand(
    int EmployeeId, DateOnly Month, byte[]? Version, IReadOnlyList<ExternalAmount> Amounts) : IRequest
{
    public override string ToString() => nameof(SaveExternalStatementCommand);
}

public sealed class SaveMonthlyEntryCommandValidator : AbstractValidator<SaveMonthlyEntryCommand>
{
    public SaveMonthlyEntryCommandValidator()
    {
        RuleFor(x => x.Month).MustBeTimesheetMonth();
        RuleFor(x => x.Values).NotNull();
        When(x => x.Values is not null, () =>
        {
            RuleFor(x => x.Values.Bonus).MustBePayAmount();
            RuleFor(x => x.Values.TransportAllowance).MustBePayAmount();
            RuleFor(x => x.Values.OtherEarnings).MustBePayAmount();
            RuleFor(x => x.Values.OtherDeductions).MustBePayAmount();
            RuleFor(x => x.Values.TaxBaseBefore).MustBeTotal();
            RuleFor(x => x.Values.MinimumWageTaxBaseBefore)
                .MustBeTotal()
                .Must((command, amount) => amount.HasValue == command.Values.TaxBaseBefore.HasValue)
                .WithMessage("Birikmiş iki matrah birlikte yazılır ya da ikisi de boş kalır.");
            RuleFor(x => x.Values.PaidDebts)
                .NotNull()
                .Must(debts => debts is null || debts.Select(d => d.GarnishmentId).Distinct().Count() == debts.Count)
                .WithMessage("Aynı icra dosyası iki kez yazılmış.");
            RuleForEach(x => x.Values.PaidDebts).ChildRules(debt => debt.RuleFor(d => d.Amount).MustBeTotal());
        });
    }
}

public sealed class SaveExternalStatementCommandValidator : AbstractValidator<SaveExternalStatementCommand>
{
    public SaveExternalStatementCommandValidator()
    {
        RuleFor(x => x.Month).MustBeTimesheetMonth();
        RuleFor(x => x.Amounts)
            .NotNull()
            .Must(amounts => amounts is null || amounts.Select(a => a.Line).Distinct().Count() == amounts.Count)
            .WithMessage("Aynı kalem iki kez yazılmış.");
        RuleForEach(x => x.Amounts).ChildRules(amount =>
        {
            amount.RuleFor(a => a.Line).IsInEnum();
            amount.RuleFor(a => a.Amount).MustBeTotal();
        });
    }
}

/// <remarks>Mesajlar girilen değeri yinelemez.</remarks>
internal static class PayAmountRules
{
    public static bool IsTotal(decimal amount) =>
        amount is >= 0m and <= GarnishmentCardValidator.MaximumAmount && decimal.Round(amount, 2) == amount;

    /// <summary>Netten brüte hesap anlamsız büyük tutarda bitmez; sınır ücretinkiyle aynıdır.</summary>
    public static void MustBePayAmount<T>(this IRuleBuilder<T, decimal> rule) => rule
        .Must(amount => IsTotal(amount) && amount <= SaveWageCommandValidator.MaximumAmount)
        .WithMessage("Tutar eksi olamaz, on milyon liradan küçük ve en çok iki ondalıklı olmalı.");

    public static void MustBeTotal<T>(this IRuleBuilder<T, decimal> rule) => rule.Must(IsTotal).WithMessage(TotalMessage);

    public static IRuleBuilderOptions<T, decimal?> MustBeTotal<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.Must(amount => amount is null || IsTotal(amount.Value)).WithMessage(TotalMessage);

    private const string TotalMessage = "Tutar eksi olamaz ve en çok iki ondalıklı olmalı.";
}

public sealed class MonthlyPayHandler(IMonthlyPayStore records) :
    IRequestHandler<SaveMonthlyEntryCommand>,
    IRequestHandler<SaveExternalStatementCommand>
{
    public Task Handle(SaveMonthlyEntryCommand request, CancellationToken cancellationToken) => records.SaveEntryAsync(
        request.EmployeeId, TimesheetMonth.Of(request.Month), request.Version, request.Values, cancellationToken);

    public Task Handle(SaveExternalStatementCommand request, CancellationToken cancellationToken) => records.SaveExternalAsync(
        request.EmployeeId, TimesheetMonth.Of(request.Month), request.Version, request.Amounts.ToDictionary(a => a.Line, a => a.Amount),
        cancellationToken);
}
