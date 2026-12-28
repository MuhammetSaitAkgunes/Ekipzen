using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Leave;

/// <summary>İzni bekleyen talep olarak açar; kararı ayrı bir adımdır.</summary>
/// <param name="EmployeeId">İzne çıkacak kişi.</param>
/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
/// <param name="Leave">Talebin alanları.</param>
public sealed record CreateLeaveCommand(int EmployeeId, Guid RequestId, LeaveDetails Leave) : IRequest<LeaveRequestDto>;

public sealed class CreateLeaveCommandValidator : AbstractValidator<CreateLeaveCommand>
{
    public CreateLeaveCommandValidator(IValidator<LeaveDetails> leave)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Leave).NotNull().SetValidator(leave);
    }
}

public sealed class CreateLeaveCommandHandler(ILeaveStore leaves) : IRequestHandler<CreateLeaveCommand, LeaveRequestDto>
{
    public Task<LeaveRequestDto> Handle(CreateLeaveCommand request, CancellationToken cancellationToken) =>
        leaves.CreateAsync(request.EmployeeId, request.RequestId, request.Leave, byEmployee: false, cancellationToken);
}
