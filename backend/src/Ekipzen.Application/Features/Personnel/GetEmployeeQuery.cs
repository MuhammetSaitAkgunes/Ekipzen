using MediatR;

namespace Ekipzen.Application.Features.Personnel;

public sealed record GetEmployeeQuery(int Id) : IRequest<EmployeeDto>;

public sealed class GetEmployeeQueryHandler(IEmployeeStore employees) : IRequestHandler<GetEmployeeQuery, EmployeeDto>
{
    public Task<EmployeeDto> Handle(GetEmployeeQuery request, CancellationToken cancellationToken) =>
        employees.GetAsync(request.Id, cancellationToken);
}
