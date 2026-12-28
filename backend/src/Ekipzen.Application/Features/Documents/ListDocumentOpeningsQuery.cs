using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Platform;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Firmanın özlük belgelerini kimin ne zaman açtığı, en yenisi önce.</summary>
public sealed record ListDocumentOpeningsQuery : IRequest<PagedResult<DocumentOpeningDto>>
{
    /// <summary>Boşsa bütün personelin belgeleri.</summary>
    public int? EmployeeId { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>Belgenin adı yoktur: kişisel bilgi taşıyabilir ve arşivde şifrelidir.</summary>
public sealed record DocumentOpeningDto
{
    public required int Id { get; init; }

    public required DateTime OpenedAtUtc { get; init; }

    /// <summary>Açanın o andaki rolü. <see cref="AccessRole.Employee"/> ise belge kişinin kendisinindir.</summary>
    public required AccessRole Role { get; init; }

    /// <summary>Açanın adı; belgenin sahibi açtıysa boştur.</summary>
    public required string? Name { get; init; }

    public required string Email { get; init; }

    /// <summary>Belgenin sahibi.</summary>
    public required int EmployeeId { get; init; }

    public required string FirstName { get; init; }

    public required string LastName { get; init; }

    /// <summary>Belgenin bugünkü türü; açıldıktan sonra düzeltilmiş olabilir.</summary>
    public required string Type { get; init; }

    /// <summary>Belgenin yüklendiği ya da çalışanın gönderdiği an.</summary>
    public required DateTime AddedAtUtc { get; init; }

    /// <summary>Arşivdeki belge değil, çalışanın gönderdiği hali açıldı.</summary>
    public required bool IsSubmission { get; init; }

    public override string ToString() => $"{nameof(DocumentOpeningDto)} {Id}";
}

/// <summary>Kaydı yalnız okur; yazan <c>DocumentOpener</c>, dosyayı verirken kendisi yazar.</summary>
public interface IDocumentOpeningReader
{
    Task<PagedResult<DocumentOpeningDto>> ListAsync(ListDocumentOpeningsQuery query, CancellationToken cancellationToken);
}

public sealed class ListDocumentOpeningsQueryValidator : AbstractValidator<ListDocumentOpeningsQuery>
{
    public ListDocumentOpeningsQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class ListDocumentOpeningsQueryHandler(IDocumentOpeningReader openings, ICurrentAccess access)
    : IRequestHandler<ListDocumentOpeningsQuery, PagedResult<DocumentOpeningDto>>
{
    /// <summary>Müşavir de kaydın konusudur; ona açılacaksa yalnız buraya ve arayüzdeki eşine eklenir.</summary>
    private static readonly AccessRole[] Readers = [AccessRole.CompanyAdmin];

    public Task<PagedResult<DocumentOpeningDto>> Handle(
        ListDocumentOpeningsQuery request, CancellationToken cancellationToken) =>
        Readers.Contains(access.Role)
            ? openings.ListAsync(request, cancellationToken)
            : throw new ForbiddenException("Belge erişim kaydını yalnız firmanın yetkilisi görür.", ErrorCodes.CompanyAdminRequired);
}
