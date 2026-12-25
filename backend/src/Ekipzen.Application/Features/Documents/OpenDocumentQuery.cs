using MediatR;

namespace Ekipzen.Application.Features.Documents;

public sealed record OpenDocumentQuery(int EmployeeId, int DocumentId) : IRequest<DocumentFile>;

public sealed class OpenDocumentQueryHandler(IEmployeeDocumentStore documents)
    : IRequestHandler<OpenDocumentQuery, DocumentFile>
{
    public Task<DocumentFile> Handle(OpenDocumentQuery request, CancellationToken cancellationToken) =>
        documents.OpenAsync(request.EmployeeId, request.DocumentId, cancellationToken);
}
