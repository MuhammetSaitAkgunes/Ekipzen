using Ekipzen.Application.Common;
using Ekipzen.Domain.Leave;
using FluentValidation;

namespace Ekipzen.Application.Features.Leave;

/// <summary>İzin defterine elle yazılan satır: açılış bakiyesi ya da düzeltme.</summary>
public sealed record LeaveAdjustment
{
    /// <summary>Yalnız <see cref="LeaveMovementKind.Opening"/> ya da <see cref="LeaveMovementKind.Adjustment"/>.</summary>
    public LeaveMovementKind? Kind { get; init; }

    /// <summary>Açılışta bakiyenin ait olduğu gün: o günün sonunda kalan izin.</summary>
    public DateOnly? Date { get; init; }

    public decimal? Days { get; init; }

    public string? Note { get; init => field = InputText.Clean(value); }

    public override string ToString() => nameof(LeaveAdjustment);
}

public sealed class LeaveAdjustmentValidator : AbstractValidator<LeaveAdjustment>
{
    private const decimal MostDays = 999;

    public LeaveAdjustmentValidator(TimeProvider clock)
    {
        RuleFor(x => x.Kind)
            .Must(kind => kind is LeaveMovementKind.Opening or LeaveMovementKind.Adjustment)
            .WithMessage("Hareketin türü seçilmeli.");
        RuleFor(x => x.Date)
            .NotNull().WithMessage("Tarih yazılmalı.")
            .Must(date => date is null || date <= clock.TodayInTurkey()).WithMessage("Tarih ileride olamaz.");
        RuleFor(x => x.Days)
            .NotNull().WithMessage("Gün sayısı yazılmalı.")
            .Must(days => days is null || (Math.Abs(days.Value) <= MostDays && days % 0.5m == 0))
            .WithMessage("Gün sayısı tam ya da buçuklu olmalı, en çok 999.")
            .Must((movement, days) => movement.Kind != LeaveMovementKind.Adjustment || days != 0)
            .WithMessage("Düzeltme sıfır gün olamaz.");
        RuleFor(x => x.Note)
            .MaximumLength(500).MustBeReadable().WithName("Açıklama")
            .Must((movement, note) => movement.Kind != LeaveMovementKind.Adjustment || note is not null)
            .WithMessage("Düzeltmenin nedeni yazılmalı.");
    }
}
