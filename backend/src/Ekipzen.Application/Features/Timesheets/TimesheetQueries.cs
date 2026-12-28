using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Timesheets;

/// <summary>Firmanın bir ayı, ada göre sayfa sayfa.</summary>
public sealed record GetCompanyTimesheetQuery : IRequest<CompanyTimesheetDto>
{
    public int Year { get; init; }

    public int Month { get; init; }

    /// <summary>Yalnız ayı belirsiz kalanlar.</summary>
    public bool OnlyUnclear { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

public sealed record GetEmployeeTimesheetQuery(int EmployeeId, int Year, int Month) : IRequest<EmployeeTimesheetDto>;

public sealed class GetCompanyTimesheetQueryValidator : AbstractValidator<GetCompanyTimesheetQuery>
{
    public GetCompanyTimesheetQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(HolidayCalendar.FirstYear, HolidayCalendar.LastYear).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetEmployeeTimesheetQueryValidator : AbstractValidator<GetEmployeeTimesheetQuery>
{
    public GetEmployeeTimesheetQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(HolidayCalendar.FirstYear, HolidayCalendar.LastYear).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
    }
}

public sealed class TimesheetQueryHandler(ITimesheetReader timesheets) :
    IRequestHandler<GetCompanyTimesheetQuery, CompanyTimesheetDto>,
    IRequestHandler<GetEmployeeTimesheetQuery, EmployeeTimesheetDto>
{
    public Task<CompanyTimesheetDto> Handle(GetCompanyTimesheetQuery request, CancellationToken cancellationToken) =>
        timesheets.OfCompanyAsync(request, cancellationToken);

    public Task<EmployeeTimesheetDto> Handle(GetEmployeeTimesheetQuery request, CancellationToken cancellationToken) =>
        timesheets.OfEmployeeAsync(request.EmployeeId, new TimesheetMonth(request.Year, request.Month), cancellationToken);
}
