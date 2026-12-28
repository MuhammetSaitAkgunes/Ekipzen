using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Leave;

/// <param name="EmployeeId">İznin sahibi.</param>
/// <param name="Id">Talep.</param>
/// <param name="Version">Talebin okunduğu andaki sürümü.</param>
/// <param name="AllowOverdraft">Bakiye yetmese de onayla.</param>
public sealed record ApproveLeaveCommand(int EmployeeId, int Id, byte[] Version, bool AllowOverdraft) : IRequest<LeaveRequestDto>;

public sealed class ApproveLeaveCommandValidator : AbstractValidator<ApproveLeaveCommand>
{
    public ApproveLeaveCommandValidator() => RuleFor(x => x.Version).NotEmpty();
}

public sealed class ApproveLeaveCommandHandler(ILeaveStore leaves) : IRequestHandler<ApproveLeaveCommand, LeaveRequestDto>
{
    public Task<LeaveRequestDto> Handle(ApproveLeaveCommand request, CancellationToken cancellationToken) =>
        leaves.ApproveAsync(request.EmployeeId, request.Id, request.Version, request.AllowOverdraft, cancellationToken);
}
