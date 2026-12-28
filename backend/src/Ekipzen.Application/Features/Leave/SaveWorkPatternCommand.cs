using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Leave;

/// <param name="EmployeeId">Boşsa firmanın düzeni yazılır.</param>
/// <param name="EffectiveFrom">Bu tarihte düzen varsa düzeltilir, yoksa eklenir.</param>
/// <param name="Version">Düzeltilen düzenin okunduğu andaki sürümü; yeni düzende boş.</param>
/// <param name="Days">Haftanın yedi günü.</param>
public sealed record SaveWorkPatternCommand(
    int? EmployeeId, DateOnly EffectiveFrom, byte[]? Version, IReadOnlyList<WorkDay> Days) : IRequest<WorkPatternDto>;

public sealed class SaveWorkPatternCommandValidator : AbstractValidator<SaveWorkPatternCommand>
{
    private static readonly DateOnly Earliest = new(2000, 1, 1);

    public SaveWorkPatternCommandValidator(IValidator<IReadOnlyList<WorkDay>> week, TimeProvider clock)
    {
        RuleFor(x => x.EffectiveFrom)
            .Must(date => date >= Earliest && date.Year <= clock.GetUtcNow().Year + 2)
            .WithMessage("Geçerlilik tarihi geçersiz.");
        RuleFor(x => x.Days).NotNull().SetValidator(week);
    }
}

public sealed class SaveWorkPatternCommandHandler(IWorkPatternStore patterns)
    : IRequestHandler<SaveWorkPatternCommand, WorkPatternDto>
{
    public Task<WorkPatternDto> Handle(SaveWorkPatternCommand request, CancellationToken cancellationToken) =>
        patterns.SaveAsync(request.EmployeeId, request.EffectiveFrom, request.Version, request.Days, cancellationToken);
}
