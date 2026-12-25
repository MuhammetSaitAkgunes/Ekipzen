using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Yanlış yüklenen belgeyi listeden çıkarır. Kaydı, nedeni ve dosyası kalır.</summary>
public sealed record WithdrawDocumentCommand(int EmployeeId, int DocumentId, string? Reason)
    : IRequest<EmployeeDocumentDto>
{
    public string? Reason { get; } = InputText.Clean(Reason);

    public override string ToString() => nameof(WithdrawDocumentCommand);
}

public sealed class WithdrawDocumentCommandValidator : AbstractValidator<WithdrawDocumentCommand>
{
    public const int MaxReasonLength = 200;

    public WithdrawDocumentCommandValidator() =>
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Neden geri çektiğinizi yazın.")
            .MaximumLength(MaxReasonLength).MustBeReadable().WithName("Neden");
}

public sealed class WithdrawDocumentCommandHandler(IEmployeeDocumentStore documents)
    : IRequestHandler<WithdrawDocumentCommand, EmployeeDocumentDto>
{
    public Task<EmployeeDocumentDto> Handle(WithdrawDocumentCommand request, CancellationToken cancellationToken) =>
        documents.WithdrawAsync(request, cancellationToken);
}
