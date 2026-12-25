using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Personnel;

/// <param name="RequestId">
/// Form açılırken üretilir, yeniden göndermede değişmez. Yanıtı ulaşmayan kayıt böylece güvenle yinelenir.
/// </param>
public sealed record CreateEmployeeCommand(Guid RequestId, EmployeeCard Employee) : IRequest<EmployeeDto>;

public sealed class CreateEmployeeCommandValidator : AbstractValidator<CreateEmployeeCommand>
{
    public CreateEmployeeCommandValidator(IValidator<EmployeeCard> card)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Employee).NotNull().SetValidator(card);
    }
}

public sealed class CreateEmployeeCommandHandler(IEmployeeStore employees)
    : IRequestHandler<CreateEmployeeCommand, EmployeeDto>
{
    public Task<EmployeeDto> Handle(CreateEmployeeCommand request, CancellationToken cancellationToken) =>
        employees.CreateAsync(request.RequestId, request.Employee, cancellationToken);
}
