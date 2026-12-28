using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Firmada karar bekleyen, çalışanların gönderdiği belgeler.</summary>
public sealed record ListPendingSubmissionsQuery : IRequest<IReadOnlyList<PendingSubmissionDto>>;

public sealed record OpenSubmissionQuery(int EmployeeId, int SubmissionId) : IRequest<DocumentFile>;

/// <param name="Document">Arşive yazılacak bilgi; firma türü ve son tarihi düzeltebilir.</param>
public sealed record AcceptSubmissionCommand(int EmployeeId, int SubmissionId, DocumentDetails Document)
    : IRequest<DocumentSubmissionDto>;

/// <param name="Message">Çalışanın okuyacağı neden.</param>
public sealed record RejectSubmissionCommand(int EmployeeId, int SubmissionId, string? Message)
    : IRequest<DocumentSubmissionDto>
{
    public string? Message { get; } = InputText.Clean(Message);

    public override string ToString() => nameof(RejectSubmissionCommand);
}

public sealed class AcceptSubmissionCommandValidator : AbstractValidator<AcceptSubmissionCommand>
{
    public AcceptSubmissionCommandValidator(IValidator<DocumentDetails> details) =>
        RuleFor(x => x.Document).NotNull().SetValidator(details);
}

public sealed class RejectSubmissionCommandValidator : AbstractValidator<RejectSubmissionCommand>
{
    public RejectSubmissionCommandValidator() =>
        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("Çalışanın ne yapması gerektiğini yazın.")
            .MaximumLength(200).MustBeReadable().WithName("Çalışana açıklama");
}

public sealed class SubmissionHandler(IDocumentSubmissionStore submissions) :
    IRequestHandler<ListPendingSubmissionsQuery, IReadOnlyList<PendingSubmissionDto>>,
    IRequestHandler<OpenSubmissionQuery, DocumentFile>,
    IRequestHandler<AcceptSubmissionCommand, DocumentSubmissionDto>,
    IRequestHandler<RejectSubmissionCommand, DocumentSubmissionDto>
{
    public Task<IReadOnlyList<PendingSubmissionDto>> Handle(
        ListPendingSubmissionsQuery request, CancellationToken cancellationToken) =>
        submissions.ListPendingAsync(cancellationToken);

    public Task<DocumentFile> Handle(OpenSubmissionQuery request, CancellationToken cancellationToken) =>
        submissions.OpenAsync(request.EmployeeId, request.SubmissionId, cancellationToken);

    public Task<DocumentSubmissionDto> Handle(AcceptSubmissionCommand request, CancellationToken cancellationToken) =>
        submissions.AcceptAsync(request.EmployeeId, request.SubmissionId, request.Document, cancellationToken);

    public Task<DocumentSubmissionDto> Handle(RejectSubmissionCommand request, CancellationToken cancellationToken) =>
        submissions.RejectAsync(request.EmployeeId, request.SubmissionId, request.Message!, cancellationToken);
}
