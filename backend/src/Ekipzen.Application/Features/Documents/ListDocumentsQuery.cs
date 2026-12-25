using MediatR;

namespace Ekipzen.Application.Features.Documents;

public sealed record ListDocumentsQuery(int EmployeeId) : IRequest<IReadOnlyList<EmployeeDocumentDto>>;

public sealed class ListDocumentsQueryHandler(IEmployeeDocumentStore documents)
    : IRequestHandler<ListDocumentsQuery, IReadOnlyList<EmployeeDocumentDto>>
{
    public Task<IReadOnlyList<EmployeeDocumentDto>> Handle(
        ListDocumentsQuery request, CancellationToken cancellationToken) =>
        documents.ListAsync(request.EmployeeId, cancellationToken);
}
