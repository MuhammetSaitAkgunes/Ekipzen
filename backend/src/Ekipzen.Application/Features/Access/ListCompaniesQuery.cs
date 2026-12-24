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
        ListCompaniesQuery request, CancellationToken cancellationToken)
    {
        // Liste firmanın içinden bir şey okumaz; firmanın açılabilmesi yeter.
        var readings = await companies.ReadAsync<ICurrentTenant, int>(
            (tenant, _) => Task.FromResult(tenant.Id), cancellationToken);

        return readings
            .Select(r => new CompanyListItemDto(r.Company.Id, r.Company.Name, r.Company.Role, r.Available))
            .ToList();
    }
}
