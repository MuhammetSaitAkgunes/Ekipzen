using Ekipzen.Application.Common;
using Ekipzen.Domain.Documents;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Documents;

/// <param name="RequestId">
/// Form açılırken üretilir, yeniden göndermede değişmez. Yanıtı ulaşmayan yükleme böylece güvenle yinelenir.
/// </param>
public sealed record UploadDocumentCommand(
    int EmployeeId, Guid RequestId, DocumentDetails Document, UploadedFile File) : IRequest<EmployeeDocumentDto>
{
    public override string ToString() => nameof(UploadDocumentCommand);
}

public sealed record UploadedFile(string FileName, byte[] Content)
{
    public const int MaxBytes = 10 * 1024 * 1024;

    public const int MaxFileNameLength = 200;

    public string FileName { get; } = DocumentFileName.Clean(FileName);

    public override string ToString() => nameof(UploadedFile);
}

internal static class UploadedFileRules
{
    public static IRuleBuilderOptions<T, UploadedFile> MustBeAcceptable<T>(this IRuleBuilderInitial<T, UploadedFile> file) =>
        file.Cascade(CascadeMode.Stop)
            .Must(f => f.Content.Length > 0).WithMessage("Dosya boş.")
            .Must(f => f.Content.Length <= UploadedFile.MaxBytes).WithMessage("Dosya en fazla 10 MB olabilir.")
            .Must(f => f.FileName.Length <= UploadedFile.MaxFileNameLength).WithMessage("Dosyanın adı çok uzun, kısaltıp yeniden seçin.")
            .Must(f => InputText.IsReadable(f.FileName))
            .WithMessage("Dosyanın adında okunamayan bir karakter var. Adını değiştirip yeniden seçin.")
            .Must(f => DocumentFormat.Of(f.FileName) is not null).WithMessage("PDF, JPG, PNG ya da Word (.docx) dosyası yükleyin.")
            .Must(f => DocumentFormat.Of(f.FileName)!.Matches(f.Content))
            .WithMessage("Dosyanın içeriği uzantısıyla uyuşmuyor. Asıl programında açıp yeniden kaydedin.");
}

public sealed class UploadDocumentCommandValidator : AbstractValidator<UploadDocumentCommand>
{
    public UploadDocumentCommandValidator(IValidator<DocumentDetails> details)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Document).NotNull().SetValidator(details);
        RuleFor(x => x.File).MustBeAcceptable();
    }
}

public sealed class UploadDocumentCommandHandler(IEmployeeDocumentStore documents)
    : IRequestHandler<UploadDocumentCommand, EmployeeDocumentDto>
{
    public Task<EmployeeDocumentDto> Handle(UploadDocumentCommand request, CancellationToken cancellationToken) =>
        documents.AddAsync(request, cancellationToken);
}
