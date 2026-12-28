using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Leave;

/// <summary>Açılış bakiyesini ya da düzeltmeyi deftere yazar, güncel hesabı döner.</summary>
/// <param name="EmployeeId">Hesabın sahibi.</param>
/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
/// <param name="Movement">Yazılacak satır.</param>
public sealed record AdjustLeaveBalanceCommand(int EmployeeId, Guid RequestId, LeaveAdjustment Movement) : IRequest<EmployeeLeaveDto>;

public sealed class AdjustLeaveBalanceCommandValidator : AbstractValidator<AdjustLeaveBalanceCommand>
{
    public AdjustLeaveBalanceCommandValidator(IValidator<LeaveAdjustment> movement)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Movement).NotNull().SetValidator(movement);
    }
}

public sealed class AdjustLeaveBalanceCommandHandler(ILeaveStore leaves, ILeaveReader reader)
    : IRequestHandler<AdjustLeaveBalanceCommand, EmployeeLeaveDto>
{
    public async Task<EmployeeLeaveDto> Handle(AdjustLeaveBalanceCommand request, CancellationToken cancellationToken)
    {
        await leaves.AdjustAsync(request.EmployeeId, request.RequestId, request.Movement, cancellationToken);
        return await reader.OfEmployeeAsync(request.EmployeeId, cancellationToken);
    }
}
