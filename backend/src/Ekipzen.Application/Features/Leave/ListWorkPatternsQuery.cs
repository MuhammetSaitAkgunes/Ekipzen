using MediatR;

namespace Ekipzen.Application.Features.Leave;

/// <summary>Firmanın ya da bir personelin kendi çalışma düzenleri, en yenisi önce.</summary>
/// <param name="EmployeeId">Boşsa firmanınkiler.</param>
public sealed record ListWorkPatternsQuery(int? EmployeeId) : IRequest<IReadOnlyList<WorkPatternDto>>;

public sealed class ListWorkPatternsQueryHandler(IWorkPatternStore patterns)
    : IRequestHandler<ListWorkPatternsQuery, IReadOnlyList<WorkPatternDto>>
{
    public Task<IReadOnlyList<WorkPatternDto>> Handle(ListWorkPatternsQuery request, CancellationToken cancellationToken) =>
        patterns.ListAsync(request.EmployeeId, cancellationToken);
}
