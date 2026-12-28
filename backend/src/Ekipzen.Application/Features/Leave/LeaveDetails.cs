using Ekipzen.Application.Common;
using Ekipzen.Domain.Leave;
using FluentValidation;

namespace Ekipzen.Application.Features.Leave;

/// <summary>İzin talebinin alanları; girişte ve okumada aynıdır.</summary>
public sealed record LeaveDetails
{
    /// <summary><see cref="LeaveCatalog"/> kodu.</summary>
    public string? Type { get; init; }

    public DateOnly? StartDate { get; init; }

    /// <summary>İznin son günü.</summary>
    public DateOnly? EndDate { get; init; }

    public string? Note { get; init => field = InputText.Clean(value); }

    /// <summary>İzin türü ve not sağlık bilgisi taşıyabilir; günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(LeaveDetails);
}

/// <remarks>Mesajlar girilen değeri yinelemez.</remarks>
public sealed class LeaveDetailsValidator : AbstractValidator<LeaveDetails>
{
    public const int LongestLeaveDays = 730;

    private static readonly DateOnly Earliest = new(2000, 1, 1);

    public LeaveDetailsValidator()
    {
        RuleFor(x => x.Type)
            .NotEmpty().WithMessage("İzin türü seçilmeli.")
            .Must(code => string.IsNullOrEmpty(code) || LeaveCatalog.Find(code) is not null).WithMessage("İzin türü geçersiz.");
        RuleFor(x => x.StartDate)
            .NotNull().WithMessage("İznin ilk günü yazılmalı.")
            .Must(date => date is null || date >= Earliest).WithMessage("İznin ilk günü geçersiz.");
        RuleFor(x => x.EndDate)
            .NotNull().WithMessage("İznin son günü yazılmalı.")
            .Must((leave, end) => end is null || leave.StartDate is null || end >= leave.StartDate)
            .WithMessage("İznin son günü ilk gününden önce olamaz.")
            .Must((leave, end) => end is null || leave.StartDate is not { } start
                || end.Value.DayNumber - start.DayNumber < LongestLeaveDays)
            .WithMessage("İzin iki yıldan uzun olamaz.");
        RuleFor(x => x.Note).MaximumLength(500).MustBeReadable().WithName("Not");
    }
}
