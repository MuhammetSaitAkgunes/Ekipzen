using Ekipzen.Application.Common;
using Ekipzen.Domain.Leave;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Leave;

public sealed record GetEmployeeLeaveQuery(int EmployeeId) : IRequest<EmployeeLeaveDto>;

/// <summary>Firmanın izinleri, en yeni tarihli önce.</summary>
public sealed record ListCompanyLeavesQuery : IRequest<PagedResult<CompanyLeaveDto>>
{
    /// <summary>Boşsa hepsi.</summary>
    public LeaveRequestStatus? Status { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>Çalışan personelin izin bakiyeleri, ada göre.</summary>
public sealed record ListLeaveBalancesQuery : IRequest<PagedResult<LeaveBalanceDto>>
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

public sealed class ListCompanyLeavesQueryValidator : AbstractValidator<ListCompanyLeavesQuery>
{
    public ListCompanyLeavesQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class ListLeaveBalancesQueryValidator : AbstractValidator<ListLeaveBalancesQuery>
{
    public ListLeaveBalancesQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class LeaveQueryHandler(ILeaveReader leaves) :
    IRequestHandler<GetEmployeeLeaveQuery, EmployeeLeaveDto>,
    IRequestHandler<ListCompanyLeavesQuery, PagedResult<CompanyLeaveDto>>,
    IRequestHandler<ListLeaveBalancesQuery, PagedResult<LeaveBalanceDto>>
{
    public Task<EmployeeLeaveDto> Handle(GetEmployeeLeaveQuery request, CancellationToken cancellationToken) =>
        leaves.OfEmployeeAsync(request.EmployeeId, cancellationToken);

    public Task<PagedResult<CompanyLeaveDto>> Handle(ListCompanyLeavesQuery request, CancellationToken cancellationToken) =>
        leaves.ListAsync(request, cancellationToken);

    public Task<PagedResult<LeaveBalanceDto>> Handle(ListLeaveBalancesQuery request, CancellationToken cancellationToken) =>
        leaves.BalancesAsync(request, cancellationToken);
}
