using Ekipzen.Application.Common;
using Ekipzen.Domain.Platform;
using MediatR;

namespace Ekipzen.Application.Features.Access;

/// <param name="Role">İsteği yapan kişinin bu firmadaki rolü.</param>
/// <param name="Available">Firma şu an açılamıyorsa <c>false</c>.</param>
public sealed record CompanyListItemDto(int Id, string Name, AccessRole Role, bool Available);

/// <summary>Kişinin girebildiği firmalar, ada göre sıralı.</summary>
public sealed record ListCompaniesQuery : IRequest<IReadOnlyList<CompanyListItemDto>>;

public sealed class ListCompaniesQueryHandler(IAccessibleCompanies companies)
    : IRequestHandler<ListCompaniesQuery, IReadOnlyList<CompanyListItemDto>>
{
    public async Task<IReadOnlyList<CompanyListItemDto>> Handle(
        ListCompaniesQuery request, CancellationToken cancellationToken) =>
        [.. (await companies.ListAsync(cancellationToken))
            .Select(c => new CompanyListItemDto(c.Company.Id, c.Company.Name, c.Company.Role, c.Available))];
}
