using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Self;

/// <param name="Submissions">Kendi gönderdikleri ve sonuçları.</param>
/// <param name="OnFile">Arşivde, türü çalışana açık belgeler; kendi gönderdiklerinden arşive geçenler burada yinelenmez.</param>
public sealed record MyDocumentsDto(IReadOnlyList<MySubmissionDto> Submissions, IReadOnlyList<MyFiledDocumentDto> OnFile);

/// <param name="Message">Kabul edilmediyse nedeni.</param>
public sealed record MySubmissionDto(
    int Id, string? Type, DateOnly? ExpiresOn, string FileName, DateTime SentAtUtc, DocumentSubmissionStatus Status, string? Message)
{
    public override string ToString() => $"{nameof(MySubmissionDto)} {Id}";

    public static MySubmissionDto From(DocumentSubmissionDto submission) => new(
        submission.Id, submission.Document.Type, submission.Document.ExpiresOn, submission.FileName, submission.SentAtUtc,
        submission.Status, submission.MessageToEmployee);
}

/// <summary>
/// Firmanın dosyasındaki belge. Firmanın verdiği dosya adı ve yazdığı açıklama yoktur: ikisi de firmanın kendi notu
/// olabilir.
/// </summary>
public sealed record MyFiledDocumentDto(int Id, string Type, DateOnly? ExpiresOn, DateTime FiledAtUtc);

public sealed record GetMyDocumentsQuery : IRequest<MyDocumentsDto>;

/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
public sealed record SendMyDocumentCommand(Guid RequestId, DocumentDetails Document, UploadedFile File) : IRequest<MySubmissionDto>
{
    public override string ToString() => nameof(SendMyDocumentCommand);
}

public sealed record TakeBackMyDocumentCommand(int Id) : IRequest;

public sealed record OpenMySubmissionQuery(int Id) : IRequest<DocumentFile>;

public sealed record OpenMyFiledDocumentQuery(int Id) : IRequest<DocumentFile>;

public sealed class SendMyDocumentCommandValidator : AbstractValidator<SendMyDocumentCommand>
{
    public SendMyDocumentCommandValidator(IValidator<DocumentDetails> details)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Document).NotNull().SetValidator(details);
        RuleFor(x => x.Document.Type)
            .Must(code => DocumentCatalog.Find(code) is null or { EmployeeCanSend: true })
            .WithMessage("Bu türü firmanız ekler. Listeden başka bir tür seçin.");
        RuleFor(x => x.File).MustBeAcceptable();
    }
}

public sealed class MyDocumentsHandler(IDocumentSubmissionStore submissions, IEmployeeDocumentStore archive, ICurrentEmployee me) :
    IRequestHandler<GetMyDocumentsQuery, MyDocumentsDto>,
    IRequestHandler<SendMyDocumentCommand, MySubmissionDto>,
    IRequestHandler<TakeBackMyDocumentCommand>,
    IRequestHandler<OpenMySubmissionQuery, DocumentFile>,
    IRequestHandler<OpenMyFiledDocumentQuery, DocumentFile>
{
    public async Task<MyDocumentsDto> Handle(GetMyDocumentsQuery request, CancellationToken cancellationToken)
    {
        var sent = await submissions.ListAsync(me.Id, cancellationToken);
        var alreadyShown = sent.Select(s => s.DocumentId).ToHashSet();
        return new MyDocumentsDto(
            [.. sent.Select(MySubmissionDto.From)],
            [.. (await VisibleAsync(cancellationToken))
                .Where(d => !alreadyShown.Contains(d.Id))
                .Select(d => new MyFiledDocumentDto(d.Id, d.Document.Type!, d.Document.ExpiresOn, d.UploadedAtUtc))]);
    }

    public async Task<MySubmissionDto> Handle(SendMyDocumentCommand request, CancellationToken cancellationToken) =>
        MySubmissionDto.From(await submissions.SendAsync(
            me.Id, request.RequestId, request.Document, request.File, cancellationToken));

    public Task Handle(TakeBackMyDocumentCommand request, CancellationToken cancellationToken) =>
        submissions.TakeBackAsync(me.Id, request.Id, cancellationToken);

    public Task<DocumentFile> Handle(OpenMySubmissionQuery request, CancellationToken cancellationToken) =>
        submissions.OpenAsync(me.Id, request.Id, cancellationToken);

    public async Task<DocumentFile> Handle(OpenMyFiledDocumentQuery request, CancellationToken cancellationToken)
    {
        // Kapalı türdeki belge için de "yok" denir: icra yazısının varlığı numara denenerek öğrenilmemeli.
        var document = (await VisibleAsync(cancellationToken)).FirstOrDefault(d => d.Id == request.Id)
            ?? throw new NotFoundException("Belge bulunamadı.");
        var file = await archive.OpenAsync(me.Id, document.Id, cancellationToken);
        var name = DocumentCatalog.Find(document.Document.Type)!.Name + Path.GetExtension(file.FileName);
        return file with { FileName = DocumentFileName.Clean(name) };
    }

    private async Task<IEnumerable<EmployeeDocumentDto>> VisibleAsync(CancellationToken cancellationToken) =>
        (await archive.ListAsync(me.Id, cancellationToken)).Where(d =>
            d.Withdrawal is null && DocumentCatalog.Find(d.Document.Type) is { EmployeeCanView: true });
}
