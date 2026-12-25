using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Personnel;

public enum EmploymentStatus
{
    /// <summary>Çalışıyor.</summary>
    Active,

    /// <summary>İşten ayrıldı.</summary>
    Left,
}

/// <summary>Sayfalı personel listesi. Çalışanlar önce, sonra ada göre sıralıdır.</summary>
public sealed record SearchEmployeesQuery : IRequest<PagedResult<EmployeeListItemDto>>
{
    /// <summary>Adın ve soyadın parçaları ya da TC kimlik numarasının 11 hanesi. Boşsa herkes.</summary>
    public string? Search { get; init => field = InputText.Clean(value); }

    /// <summary>Boşsa çalışan da ayrılan da gelir.</summary>
    public EmploymentStatus? Status { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;

    /// <summary>Aranan yalnız rakamsa bitişik hali, değilse <c>null</c>.</summary>
    public string? NationalId() =>
        InputText.Compact(Search) is { } compact && IdentityNumbers.IsDigits(compact) ? compact : null;

    /// <summary>Aranan metin TC olabilir.</summary>
    public override string ToString() => nameof(SearchEmployeesQuery);
}

public sealed class SearchEmployeesQueryValidator : AbstractValidator<SearchEmployeesQuery>
{
    public SearchEmployeesQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(100).WithName("Arama")
            .MustBeReadable()
            .Must((query, _) => query.NationalId() is not { } id || id.Length == IdentityNumbers.NationalIdLength)
            .WithMessage("TC kimlik numarasıyla aramak için 11 hanenin tamamını yazın.");
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class SearchEmployeesQueryHandler(IEmployeeStore employees)
    : IRequestHandler<SearchEmployeesQuery, PagedResult<EmployeeListItemDto>>
{
    public Task<PagedResult<EmployeeListItemDto>> Handle(
        SearchEmployeesQuery request, CancellationToken cancellationToken) =>
        employees.SearchAsync(request, cancellationToken);
}
