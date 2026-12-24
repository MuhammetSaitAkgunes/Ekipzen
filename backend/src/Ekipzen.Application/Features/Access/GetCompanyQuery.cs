using Ekipzen.Application.Common;
using Ekipzen.Domain.Platform;
using MediatR;

namespace Ekipzen.Application.Features.Access;

/// <param name="Role">İsteği yapan kişinin bu firmadaki rolü.</param>
public sealed record CompanyDto(int Id, string Name, AccessRole Role);

/// <summary>Adresteki firma. Firma numarası taşımaz: hangi firma olduğunu erişim kapısı belirler.</summary>
public sealed record GetCompanyQuery : IRequest<CompanyDto>;

public sealed class GetCompanyQueryHandler(ICurrentTenant tenant, ICurrentAccess access)
    : IRequestHandler<GetCompanyQuery, CompanyDto>
{
    public Task<CompanyDto> Handle(GetCompanyQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new CompanyDto(tenant.Id, access.CompanyName, access.Role));
}
