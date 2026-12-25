using Ekipzen.Application.Common;
using MediatR;

namespace Ekipzen.Application.Features.Documents;

public sealed record AllGapsDto(IReadOnlyList<RequiredTypeDto> Types, IReadOnlyList<CompanyGapsItemDto> Companies);

/// <param name="Available">Firma şu an okunamıyorsa <c>false</c>; o zaman <paramref name="Employees"/> boştur.</param>
public sealed record CompanyGapsItemDto(
    int Id, string Name, bool Available, IReadOnlyList<EmployeeGapsDto> Employees);

/// <summary>Kişinin girebildiği bütün firmaların eksik belgeleri. Eksiği olmayan firma da listededir.</summary>
public sealed record ListAllGapsQuery : IRequest<AllGapsDto>;

public sealed class ListAllGapsQueryHandler(IAccessibleCompanies companies)
    : IRequestHandler<ListAllGapsQuery, AllGapsDto>
{
    public async Task<AllGapsDto> Handle(ListAllGapsQuery request, CancellationToken cancellationToken)
    {
        var readings = await companies.ReadAsync<IDocumentGapReader, IReadOnlyList<EmployeeGapsDto>>(
            (gaps, limit) => gaps.ReadAsync(limit), cancellationToken);

        return new AllGapsDto(
            RequiredTypeDto.All,
            [.. readings.Select(r => new CompanyGapsItemDto(r.Company.Id, r.Company.Name, r.Available, r.Result ?? []))]);
    }
}
