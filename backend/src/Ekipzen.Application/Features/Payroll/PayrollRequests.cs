using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Timesheets;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Payroll;

public sealed record GetPayrollMonthQuery(DateOnly Month) : IRequest<PayrollMonthDto>;

public sealed record GetPayrollPersonQuery(DateOnly Month, int EmployeeId) : IRequest<PayrollPersonDetailDto>;

/// <summary>Müşavir ayın bordrosunu onaylar.</summary>
public sealed record ApprovePayrollCommand(DateOnly Month, Guid RequestId, string Fingerprint, bool AcceptsOpenItems) : IRequest
{
    /// <summary>Özet ücretlerden türer, günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(ApprovePayrollCommand);
}

/// <summary>Müşavir onayını geri alır.</summary>
public sealed record WithdrawPayrollCommand(DateOnly Month, int PayrollId, string? Reason) : IRequest
{
    public string? Reason { get; } = InputText.Clean(Reason);

    /// <summary>Gerekçede kişi adı ya da ücret geçebilir, günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(WithdrawPayrollCommand);
}

public sealed class GetPayrollMonthQueryValidator : AbstractValidator<GetPayrollMonthQuery>
{
    public GetPayrollMonthQueryValidator() => RuleFor(x => x.Month).MustBeTimesheetMonth();
}

public sealed class GetPayrollPersonQueryValidator : AbstractValidator<GetPayrollPersonQuery>
{
    public GetPayrollPersonQueryValidator() => RuleFor(x => x.Month).MustBeTimesheetMonth();
}

public sealed class ApprovePayrollCommandValidator : AbstractValidator<ApprovePayrollCommand>
{
    public ApprovePayrollCommandValidator()
    {
        RuleFor(x => x.Month).MustBeTimesheetMonth();
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Fingerprint).NotEmpty().MaximumLength(64);
    }
}

public sealed class WithdrawPayrollCommandValidator : AbstractValidator<WithdrawPayrollCommand>
{
    public WithdrawPayrollCommandValidator()
    {
        RuleFor(x => x.Month).MustBeTimesheetMonth();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Onayın neden geri alındığı yazılmalı.")
            .MaximumLength(500).MustBeReadable().WithName("Gerekçe");
    }
}

/// <remarks>
/// Firma yetkilisi bordroyu görür ve girdilerini yazar, ama onaylayamaz: hesabı denetleyen müşavirdir, çalışan da bordrosunu
/// ancak onun onayıyla görür.
/// </remarks>
public sealed class PayrollHandler(IPayrollReader payrolls, IPayrollStore store, ICurrentAccess access) :
    IRequestHandler<GetPayrollMonthQuery, PayrollMonthDto>,
    IRequestHandler<GetPayrollPersonQuery, PayrollPersonDetailDto>,
    IRequestHandler<ApprovePayrollCommand>,
    IRequestHandler<WithdrawPayrollCommand>
{
    public Task<PayrollMonthDto> Handle(GetPayrollMonthQuery request, CancellationToken cancellationToken) =>
        payrolls.OfMonthAsync(TimesheetMonth.Of(request.Month), cancellationToken);

    public Task<PayrollPersonDetailDto> Handle(GetPayrollPersonQuery request, CancellationToken cancellationToken) =>
        payrolls.OfEmployeeAsync(TimesheetMonth.Of(request.Month), request.EmployeeId, cancellationToken);

    public Task Handle(ApprovePayrollCommand request, CancellationToken cancellationToken)
    {
        EnsureAdvisor();
        return store.ApproveAsync(
            TimesheetMonth.Of(request.Month), request.RequestId, request.Fingerprint, request.AcceptsOpenItems, cancellationToken);
    }

    public Task Handle(WithdrawPayrollCommand request, CancellationToken cancellationToken)
    {
        EnsureAdvisor();
        return store.WithdrawAsync(TimesheetMonth.Of(request.Month), request.PayrollId, request.Reason!, cancellationToken);
    }

    private void EnsureAdvisor()
    {
        if (access.Role != AccessRole.Advisor)
        {
            throw new ForbiddenException(
                "Bordroyu yalnız mali müşavir onaylayabilir ve onayını geri alabilir.", ErrorCodes.AdvisorRequired);
        }
    }
}
