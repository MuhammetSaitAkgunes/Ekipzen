using Ekipzen.Application.Common;
using Ekipzen.Domain.Leave;
using FluentValidation;

namespace Ekipzen.Application.Features.Leave;

/// <param name="EffectiveFrom">Düzenin geçerli olduğu ilk gün; firmada her tarihte tek düzen vardır.</param>
/// <param name="Version">Düzeltirken geri gönderilir.</param>
/// <param name="Days">Pazartesiden pazara yedi gün.</param>
public sealed record WorkPatternDto(DateOnly EffectiveFrom, byte[] Version, IReadOnlyList<WorkDay> Days);

/// <param name="Minutes">Ara dinlenmesi hariç çalışma süresi. Çalışılmayan günde sıfır.</param>
public sealed record WorkDay(DayOfWeek Day, DayKind Kind, int Minutes);

public sealed class WorkWeekValidator : AbstractValidator<IReadOnlyList<WorkDay>>
{
    public WorkWeekValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x)
            .Must(days => days.All(d => d is not null) && days.Select(d => d.Day).Order().SequenceEqual(Enum.GetValues<DayOfWeek>()))
            .WithMessage("Haftanın yedi günü de birer kez yazılmalı.");
        RuleFor(x => x)
            .Must(days => days.All(d => Enum.IsDefined(d.Kind)))
            .WithMessage("Gün türü geçersiz.")
            .Must(days => days.All(d => d.Kind == DayKind.Work ? d.Minutes is > 0 and <= WorkTimeRules.DailyMinutes : d.Minutes == 0))
            .WithMessage("Çalışılan günün süresi en çok 11 saat olabilir ve boş bırakılamaz.")
            .Must(days => days.Sum(d => d.Minutes) <= WorkTimeRules.WeeklyMinutes)
            .WithMessage("Haftalık çalışma süresi 45 saati geçemez. Fazlası fazla çalışmadır, düzene yazılmaz.")
            .Must(days => days.Any(d => d.Kind == DayKind.Work))
            .WithMessage("En az bir çalışma günü olmalı.")
            .Must(days => days.Any(d => d.Kind == DayKind.WeeklyRest))
            .WithMessage("En az bir gün hafta tatili olmalı.");
    }
}
