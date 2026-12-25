using MediatR;

namespace Ekipzen.Application.Features.Documents;

public sealed record CompanyGapsDto(IReadOnlyList<RequiredTypeDto> Types, IReadOnlyList<EmployeeGapsDto> Employees);

/// <summary>Adresteki firmanın eksik belgeleri.</summary>
public sealed record ListCompanyGapsQuery : IRequest<CompanyGapsDto>;

public sealed class ListCompanyGapsQueryHandler(IDocumentGapReader gaps)
    : IRequestHandler<ListCompanyGapsQuery, CompanyGapsDto>
{
    public async Task<CompanyGapsDto> Handle(ListCompanyGapsQuery request, CancellationToken cancellationToken) =>
        new(RequiredTypeDto.All, await gaps.ReadAsync(cancellationToken));
}
