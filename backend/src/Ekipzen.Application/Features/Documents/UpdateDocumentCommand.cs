using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Documents;

/// <param name="Version">Belgenin okunduğu andaki sürümü; arada değiştiyse düzeltme reddedilir.</param>
public sealed record UpdateDocumentCommand(int EmployeeId, int DocumentId, byte[] Version, DocumentDetails Document)
    : IRequest<EmployeeDocumentDto>;

public sealed class UpdateDocumentCommandValidator : AbstractValidator<UpdateDocumentCommand>
{
    public UpdateDocumentCommandValidator(IValidator<DocumentDetails> details)
    {
        RuleFor(x => x.Version).NotEmpty();
        RuleFor(x => x.Document).NotNull().SetValidator(details);
    }
}

public sealed class UpdateDocumentCommandHandler(IEmployeeDocumentStore documents)
    : IRequestHandler<UpdateDocumentCommand, EmployeeDocumentDto>
{
    public Task<EmployeeDocumentDto> Handle(UpdateDocumentCommand request, CancellationToken cancellationToken) =>
        documents.UpdateAsync(request, cancellationToken);
}
