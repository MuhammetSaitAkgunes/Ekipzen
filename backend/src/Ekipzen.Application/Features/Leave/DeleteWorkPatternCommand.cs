using MediatR;

namespace Ekipzen.Application.Features.Leave;

/// <summary>Yanlış tarihle girilen düzeni siler. Onaylanmış izinlerin sayılan günü değişmez.</summary>
public sealed record DeleteWorkPatternCommand(int? EmployeeId, DateOnly EffectiveFrom) : IRequest;

public sealed class DeleteWorkPatternCommandHandler(IWorkPatternStore patterns) : IRequestHandler<DeleteWorkPatternCommand>
{
    public Task Handle(DeleteWorkPatternCommand request, CancellationToken cancellationToken) =>
        patterns.DeleteAsync(request.EmployeeId, request.EffectiveFrom, cancellationToken);
}
