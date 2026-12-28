using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Pay;

/// <param name="EmployeeId">Boşsa firmanın kuralları.</param>
public sealed record GetPayRulesQuery(int? EmployeeId) : IRequest<PayRulesDto>;

public sealed record ListWagesQuery(int EmployeeId) : IRequest<IReadOnlyList<WageDto>>;

public sealed record GetEmployeePayQuery(int EmployeeId, int Year, int Month) : IRequest<EmployeePayDto>;

public sealed class GetEmployeePayQueryValidator : AbstractValidator<GetEmployeePayQuery>
{
    public GetEmployeePayQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(HolidayCalendar.FirstYear, HolidayCalendar.LastYear).WithMessage(TimesheetPeriod.OutOfRange);
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
    }
}

public sealed class PayQueryHandler(IPayRuleStore rules, IWageStore wages, IPayReader pay) :
    IRequestHandler<GetPayRulesQuery, PayRulesDto>,
    IRequestHandler<ListWagesQuery, IReadOnlyList<WageDto>>,
    IRequestHandler<GetEmployeePayQuery, EmployeePayDto>
{
    public Task<PayRulesDto> Handle(GetPayRulesQuery request, CancellationToken cancellationToken) =>
        rules.ReadAsync(request.EmployeeId, cancellationToken);

    public Task<IReadOnlyList<WageDto>> Handle(ListWagesQuery request, CancellationToken cancellationToken) =>
        wages.ListAsync(request.EmployeeId, cancellationToken);

    public Task<EmployeePayDto> Handle(GetEmployeePayQuery request, CancellationToken cancellationToken) =>
        pay.OfEmployeeAsync(request.EmployeeId, new TimesheetMonth(request.Year, request.Month), cancellationToken);
}
