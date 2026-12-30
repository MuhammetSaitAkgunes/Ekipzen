using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Retention;

/// <summary>
/// Bir kişinin, saklama süresi dolmuş belgelerini kalıcı olarak siler. Ya hepsi silinir ya hiçbiri. Yanıtı ulaşmayan istek
/// aynen yinelenebilir; silinmiş belge ikinci kez kaydedilmez, dosyası kalmışsa o da kaldırılır.
/// </summary>
/// <param name="EmployeeId">Belgelerin sahibi.</param>
/// <param name="Documents">Arşivdeki belgeler, ekranda görülen halleriyle.</param>
/// <param name="Submissions">Arşive girmemiş gönderiler, ekranda görülen halleriyle.</param>
/// <param name="ConfirmedPermanent">Kişi, silinenin geri gelmeyeceği uyarısını ayrıca onayladı.</param>
public sealed record EraseDocumentsCommand(
    int EmployeeId, IReadOnlyList<SeenDocument> Documents, IReadOnlyList<SeenSubmission> Submissions, bool ConfirmedPermanent)
    : IRequest<ErasureResultDto>;

/// <param name="Version">Belgenin listede gelen sürümü; arada düzeltilen belge silinmez.</param>
public sealed record SeenDocument(int Id, byte[] Version);

/// <param name="State">Gönderinin listede gelen hali; arada sonuçlanan gönderi silinmez.</param>
public sealed record SeenSubmission(int Id, ExpiredDocumentState State);

/// <summary>
/// Onayı yazılmış ama dosyası diskten kaldırılamamış bütün silmeleri tamamlar. Kaldırıldıktan sonra geri gelmiş, örneğin yedekten
/// konmuş dosyayı da kaldırır.
/// </summary>
public sealed record FinishErasuresCommand : IRequest<ErasureResultDto>;

/// <param name="FilesRemaining">
/// Firmanın silinmiş belgelerinden, dosyası henüz diskten kaldırılamayanlar; önceki silmelerden kalanlar da sayılır. Belgeler
/// silinmiştir, yalnız dosya kaldırma yinelenir.
/// </param>
public sealed record ErasureResultDto(int FilesRemaining);

public interface IDocumentEraser
{
    /// <exception cref="NotFoundException">Personel ya da belgelerden biri bu firmada yok.</exception>
    /// <exception cref="ConflictException">
    /// Kişi çalışıyor, belgelerden birinin süresi dolmamış ya da belge listelendikten sonra değişmiş. Hiçbiri silinmemiştir.
    /// </exception>
    Task<ErasureResultDto> EraseAsync(EraseDocumentsCommand request, CancellationToken cancellationToken);

    Task<ErasureResultDto> FinishAsync(CancellationToken cancellationToken);
}

public sealed class EraseDocumentsCommandValidator : AbstractValidator<EraseDocumentsCommand>
{
    /// <summary>Bir kişinin dosyasına bol bol yeter; kilit altında uzun süren tek istek olmasın.</summary>
    public const int MaxDocuments = 500;

    public EraseDocumentsCommandValidator()
    {
        RuleFor(x => x.Documents).NotNull();
        RuleForEach(x => x.Documents).NotNull().ChildRules(seen => seen.RuleFor(d => d.Version).NotNull());
        RuleFor(x => x.Submissions).NotNull();
        RuleForEach(x => x.Submissions).NotNull();
        RuleFor(x => x).Must(x => CountOf(x) is > 0 and <= MaxDocuments)
            .WithName(nameof(EraseDocumentsCommand.Documents))
            .WithMessage($"En az bir, en çok {MaxDocuments} belge seçin.");
        RuleFor(x => x.ConfirmedPermanent).Equal(true)
            .WithMessage("Silinen belge geri getirilemez. Silmek için bunu ayrıca onaylayın.");
    }

    private static int CountOf(EraseDocumentsCommand request) =>
        (request.Documents?.Count ?? 0) + (request.Submissions?.Count ?? 0);
}

public sealed class DocumentErasureHandler(IDocumentEraser eraser, ICurrentAccess access) :
    IRequestHandler<EraseDocumentsCommand, ErasureResultDto>,
    IRequestHandler<FinishErasuresCommand, ErasureResultDto>
{
    public Task<ErasureResultDto> Handle(EraseDocumentsCommand request, CancellationToken cancellationToken)
    {
        access.RequireCompanyAdmin();
        return eraser.EraseAsync(request, cancellationToken);
    }

    public Task<ErasureResultDto> Handle(FinishErasuresCommand request, CancellationToken cancellationToken)
    {
        access.RequireCompanyAdmin();
        return eraser.FinishAsync(cancellationToken);
    }
}
