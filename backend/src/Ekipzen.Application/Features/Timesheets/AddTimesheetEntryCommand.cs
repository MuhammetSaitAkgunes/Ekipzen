using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Timesheets;

/// <summary>Puantaj kaydı ekler ya da var olanı yenisiyle değiştirir.</summary>
/// <param name="EmployeeId">Kaydın sahibi.</param>
/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
/// <param name="Entry">Kaydın alanları.</param>
/// <param name="Replaced">Düzeltmeyse, yerine geçilen kayıt.</param>
public sealed record AddTimesheetEntryCommand(int EmployeeId, Guid RequestId, TimesheetEntryDetails Entry, ReplacedEntry? Replaced)
    : IRequest<TimesheetEntryDto>;

public sealed class AddTimesheetEntryCommandValidator : AbstractValidator<AddTimesheetEntryCommand>
{
    public AddTimesheetEntryCommandValidator(IValidator<TimesheetEntryDetails> entry)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Entry).NotNull().SetValidator(entry);
        RuleFor(x => x.Replaced!.Version).NotEmpty().When(x => x.Replaced is not null);
    }
}

public sealed class AddTimesheetEntryCommandHandler(ITimesheetStore timesheets)
    : IRequestHandler<AddTimesheetEntryCommand, TimesheetEntryDto>
{
    public Task<TimesheetEntryDto> Handle(AddTimesheetEntryCommand request, CancellationToken cancellationToken) =>
        timesheets.AddAsync(request.EmployeeId, request.RequestId, request.Entry, request.Replaced, cancellationToken);
}
