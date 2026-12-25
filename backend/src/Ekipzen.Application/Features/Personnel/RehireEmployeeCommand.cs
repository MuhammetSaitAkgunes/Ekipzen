using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Personnel;

/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
/// <param name="Version">Kartın okunduğu andaki sürümü.</param>
/// <param name="Employee">Kişinin kartı; iş bilgileri yeni dönemindir.</param>
public sealed record RehireEmployeeCommand(int Id, Guid RequestId, byte[] Version, EmployeeCard Employee)
    : IRequest<EmployeeDto>;

public sealed class RehireEmployeeCommandValidator : AbstractValidator<RehireEmployeeCommand>
{
    public RehireEmployeeCommandValidator(IValidator<EmployeeCard> card)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Version).NotEmpty();
        RuleFor(x => x.Employee).NotNull().SetValidator(card);
    }
}

public sealed class RehireEmployeeCommandHandler(IEmployeeStore employees)
    : IRequestHandler<RehireEmployeeCommand, EmployeeDto>
{
    public Task<EmployeeDto> Handle(RehireEmployeeCommand request, CancellationToken cancellationToken) =>
        employees.RehireAsync(request.Id, request.RequestId, request.Version, request.Employee, cancellationToken);
}
