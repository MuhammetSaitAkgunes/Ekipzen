using MediatR;

namespace Ekipzen.Application.Features.Garnishments;

public sealed record ListGarnishmentsQuery(int EmployeeId) : IRequest<IReadOnlyList<GarnishmentDto>>;

public sealed class ListGarnishmentsQueryHandler(IGarnishmentStore garnishments)
    : IRequestHandler<ListGarnishmentsQuery, IReadOnlyList<GarnishmentDto>>
{
    public Task<IReadOnlyList<GarnishmentDto>> Handle(
        ListGarnishmentsQuery request, CancellationToken cancellationToken) =>
        garnishments.ListAsync(request.EmployeeId, cancellationToken);
}
