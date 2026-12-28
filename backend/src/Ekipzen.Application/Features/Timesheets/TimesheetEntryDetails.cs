using Ekipzen.Application.Common;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using FluentValidation;

namespace Ekipzen.Application.Features.Timesheets;

/// <summary>Puantaj kaydının alanları; girişte ve okumada aynıdır.</summary>
public sealed record TimesheetEntryDetails
{
    public TimesheetEntryKind? Kind { get; init; }

    public DateOnly? StartDate { get; init; }

    /// <summary>Son gün. Çalışmada ilk günle aynıdır; yemek gününde ayın son günüdür.</summary>
    public DateOnly? EndDate { get; init; }

    public int? Minutes { get; init; }

    public int? MealDays { get; init; }

    /// <summary><see cref="MissingReasonCatalog"/> kodu.</summary>
    public string? Reason { get; init; }

    public string? Note { get; init => field = InputText.Clean(value); }

    /// <summary>Neden ve not sağlık ya da ceza bilgisi taşıyabilir; günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(TimesheetEntryDetails);
}

/// <remarks>Mesajlar girilen değeri yinelemez.</remarks>
public sealed class TimesheetEntryDetailsValidator : AbstractValidator<TimesheetEntryDetails>
{
    public const int LongestAbsenceDays = 366;

    private const int MinutesInDay = 24 * 60;

    public TimesheetEntryDetailsValidator(TimeProvider clock)
    {
        RuleFor(x => x.Kind).NotNull().WithMessage("Kaydın türü seçilmeli.").IsInEnum().WithMessage("Kaydın türü geçersiz.");
        RuleFor(x => x.StartDate)
            .NotNull().WithMessage("Tarih yazılmalı.")
            .Must(date => date is null || TimesheetPeriod.Covers(date.Value)).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.EndDate)
            .NotNull().WithMessage("Son gün yazılmalı.")
            .Must((entry, end) => end is null || end >= entry.StartDate).WithMessage("Son gün ilk günden önce olamaz.")
            .Must(date => date is null || TimesheetPeriod.Covers(date.Value)).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.Note).MaximumLength(500).MustBeReadable().WithName("Not");

        When(x => x.Kind == TimesheetEntryKind.Absence, AbsenceRules).Otherwise(() =>
            RuleFor(x => x.Reason).Null().WithMessage("Neden yalnız eksik günde seçilir."));
        When(x => x.Kind?.IsWork() == true, () => WorkRules(clock)).Otherwise(() =>
            RuleFor(x => x.Minutes).Null().WithMessage("Süre yalnız çalışmada yazılır."));
        When(x => x.Kind == TimesheetEntryKind.MealDays, MealRules).Otherwise(() =>
            RuleFor(x => x.MealDays).Null().WithMessage("Yemek günü ayrı bir kayıttır."));
    }

    private void AbsenceRules()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Eksik günün nedeni seçilmeli.")
            .Must(code => string.IsNullOrEmpty(code) || MissingReasonCatalog.Find(code) is not null).WithMessage("Neden geçersiz.");
        RuleFor(x => x.EndDate)
            .Must((entry, end) => end is null || entry.StartDate is not { } start
                || end.Value.DayNumber - start.DayNumber < LongestAbsenceDays)
            .WithMessage("Eksik gün kaydı bir yıldan uzun olamaz.");
    }

    private void WorkRules(TimeProvider clock)
    {
        RuleFor(x => x.StartDate)
            .Must(date => date is null || date <= clock.TodayInTurkey()).WithMessage("Çalışma ileri bir güne yazılamaz.");
        RuleFor(x => x.EndDate)
            .Must((entry, end) => end is null || end == entry.StartDate).WithMessage("Çalışma tek güne yazılır.");
        RuleFor(x => x.Minutes)
            .NotNull().WithMessage("Süre yazılmalı.")
            .Must(minutes => minutes is null or (> 0 and <= MinutesInDay)).WithMessage("Süre bir günü aşamaz, sıfır da olamaz.")
            .Must(minutes => minutes is null || minutes % TimesheetRules.StepMinutes == 0)
            .WithMessage("Süre yarım saatin katı olmalı: yarım saatten azı yarım saat, fazlası bir saat sayılır.");
    }

    private void MealRules()
    {
        RuleFor(x => x.EndDate)
            .Must((entry, end) => entry.StartDate is not { } start || end is null
                || (start == TimesheetMonth.Of(start).First && end == TimesheetMonth.Of(start).Last))
            .WithMessage("Yemek günü ayın tamamı için yazılır.");
        RuleFor(x => x.MealDays)
            .NotNull().WithMessage("Yemek günü yazılmalı.")
            .Must((entry, days) => days is null || entry.StartDate is not { } start
                || (days >= 0 && days <= TimesheetMonth.Of(start).Length))
            .WithMessage("Yemek günü ayın gün sayısını aşamaz.");
    }
}

/// <summary>Puantaj yalnız resmî tatilleri bilinen yıllarda tutulur: ötekilerde tatil günü çalışma günü sanılırdı.</summary>
public static class TimesheetPeriod
{
    public static string OutOfRange { get; } =
        $"Puantaj yalnız {HolidayCalendar.FirstYear}-{HolidayCalendar.LastYear} yıllarında tutulur; ötekilerin resmî tatilleri takvimde yok.";

    public static bool Covers(DateOnly date) => HolidayCalendar.Covers(date, date);
}
