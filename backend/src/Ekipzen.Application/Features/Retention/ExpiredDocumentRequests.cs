using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Retention;

/// <summary>Saklama süresi dolan belgeler, kişi kişi; süresi en önce dolan başta.</summary>
public sealed record ListExpiredDocumentsQuery : IRequest<PagedResult<ExpiredPersonDto>>, IPagedQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>Silinen belgelerin kaydı, en yenisi önce.</summary>
public sealed record ListErasuresQuery : IRequest<PagedResult<ErasureDto>>, IPagedQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;

    /// <summary>Yalnız dosyası henüz diskten kaldırılamayanlar.</summary>
    public bool Unfinished { get; init; }
}

public interface IPagedQuery
{
    int Page { get; }

    int PageSize { get; }
}

/// <summary>İşten ayrılmış bir kişi ve saklama süresi dolan belgeleri.</summary>
public sealed record ExpiredPersonDto(
    int EmployeeId, string FirstName, string LastName, DateOnly LeftOn, IReadOnlyList<ExpiredDocumentDto> Documents)
{
    public override string ToString() => $"{nameof(ExpiredPersonDto)} {EmployeeId}";
}

/// <param name="Id">Arşivdeki belgenin ya da <paramref name="State"/> gönderiyse gönderinin numarası.</param>
/// <param name="Version">Silerken geri gönderilir; gönderi sonuçlandıktan sonra değişmediği için onda boştur.</param>
/// <param name="FileName">Çalışanın geri aldığı gönderide boştur: firma onu görmeden geri alınmış olabilir.</param>
/// <param name="KeptUntil">Belgenin saklanması gereken son gün.</param>
/// <param name="Unreadable">Kaydın şifresi çözülemedi; türü ve tarihleri doğrudur, silinebilir.</param>
public sealed record ExpiredDocumentDto(
    int Id, ExpiredDocumentState State, byte[]? Version, string Type, string? FileName, DateTime AddedAtUtc, DateOnly KeptUntil,
    bool Unreadable)
{
    public override string ToString() => $"{nameof(ExpiredDocumentDto)} {Id}";
}

public enum ExpiredDocumentState
{
    /// <summary>Arşivde.</summary>
    OnFile,

    /// <summary>Arşivden geri çekilmiş.</summary>
    Withdrawn,

    /// <summary>Çalışanın gönderdiği, firmanın karar vermediği belge.</summary>
    SubmissionPending,

    /// <summary>Çalışanın gönderdiği, firmanın kabul etmediği belge.</summary>
    SubmissionRejected,

    /// <summary>Çalışanın gönderip geri aldığı belge; dosyası o gün silinmiştir, kaydı durur.</summary>
    SubmissionTakenBack,
}

/// <param name="FileRemovedAtUtc">Boşsa dosya henüz diskten kaldırılamadı; belge yine de hiçbir yerden açılmaz.</param>
public sealed record ErasureDto(
    int Id, int EmployeeId, string FirstName, string LastName, string Type, bool IsSubmission, DateOnly KeptUntil,
    DateTime ApprovedAtUtc, string ApprovedByName, string ApprovedByEmail, DateTime? FileRemovedAtUtc)
{
    public override string ToString() => $"{nameof(ErasureDto)} {Id}";
}

public interface IRetentionReader
{
    Task<PagedResult<ExpiredPersonDto>> ListExpiredAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<PagedResult<ErasureDto>> ListErasuresAsync(ListErasuresQuery query, CancellationToken cancellationToken);
}

public abstract class PagedQueryValidator<TQuery> : AbstractValidator<TQuery>
    where TQuery : IPagedQuery
{
    protected PagedQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class ListExpiredDocumentsQueryValidator : PagedQueryValidator<ListExpiredDocumentsQuery>;

public sealed class ListErasuresQueryValidator : PagedQueryValidator<ListErasuresQuery>;

public sealed class RetentionListHandler(IRetentionReader reader, ICurrentAccess access) :
    IRequestHandler<ListExpiredDocumentsQuery, PagedResult<ExpiredPersonDto>>,
    IRequestHandler<ListErasuresQuery, PagedResult<ErasureDto>>
{
    public Task<PagedResult<ExpiredPersonDto>> Handle(ListExpiredDocumentsQuery request, CancellationToken cancellationToken)
    {
        access.RequireCompanyAdmin();
        return reader.ListExpiredAsync(request.Page, request.PageSize, cancellationToken);
    }

    public Task<PagedResult<ErasureDto>> Handle(ListErasuresQuery request, CancellationToken cancellationToken)
    {
        access.RequireCompanyAdmin();
        return reader.ListErasuresAsync(request, cancellationToken);
    }
}
