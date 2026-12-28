using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Timesheets;

/// <summary>Yanlış girilen kaydı geri alır; kayıt silinmez, puantajda sayılmaz.</summary>
public sealed record WithdrawTimesheetEntryCommand(int EmployeeId, int Id, byte[] Version) : IRequest;

public sealed class WithdrawTimesheetEntryCommandValidator : AbstractValidator<WithdrawTimesheetEntryCommand>
{
    public WithdrawTimesheetEntryCommandValidator() => RuleFor(x => x.Version).NotEmpty();
}

public sealed class WithdrawTimesheetEntryCommandHandler(ITimesheetStore timesheets) : IRequestHandler<WithdrawTimesheetEntryCommand>
{
    public Task Handle(WithdrawTimesheetEntryCommand request, CancellationToken cancellationToken) =>
        timesheets.WithdrawAsync(request.EmployeeId, request.Id, request.Version, cancellationToken);
}
