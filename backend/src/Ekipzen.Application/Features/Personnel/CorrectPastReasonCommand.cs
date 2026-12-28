using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Personnel;

/// <summary>Biten dönemin ayrılış nedeni. SGK nedeni sonradan değiştirebilir; dönemin gerisi değişmez.</summary>
/// <param name="Id">Personelin numarası.</param>
/// <param name="PastEmploymentId">Biten dönemin numarası.</param>
/// <param name="Version">Kartın okunduğu andaki sürümü.</param>
/// <param name="TerminationReason">SGK'nın kodu; boşsa neden silinir.</param>
public sealed record CorrectPastReasonCommand(int Id, int PastEmploymentId, byte[] Version, string? TerminationReason)
    : IRequest<EmployeeDto>
{
    /// <summary>Ayrılış nedeni günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(CorrectPastReasonCommand);
}

public sealed class CorrectPastReasonCommandValidator : AbstractValidator<CorrectPastReasonCommand>
{
    public CorrectPastReasonCommandValidator()
    {
        RuleFor(x => x.Version).NotEmpty();
        RuleFor(x => x.TerminationReason).MustBeTerminationReason();
    }
}

public sealed class CorrectPastReasonCommandHandler(IEmployeeStore employees)
    : IRequestHandler<CorrectPastReasonCommand, EmployeeDto>
{
    public Task<EmployeeDto> Handle(CorrectPastReasonCommand request, CancellationToken cancellationToken) =>
        employees.CorrectPastReasonAsync(
            request.Id, request.PastEmploymentId, request.Version, request.TerminationReason, cancellationToken);
}
