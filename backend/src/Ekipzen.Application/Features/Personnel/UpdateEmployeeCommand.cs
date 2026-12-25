using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Personnel;

/// <param name="Version">Kartın okunduğu andaki sürümü; arada değiştiyse düzeltme reddedilir.</param>
/// <param name="DatesWereWrong">
/// Biten bir çalışma dönemini silen düzeltmede zorunlu: kişi geri dönmedi, tarih yanlış yazılmıştı.
/// </param>
public sealed record UpdateEmployeeCommand(int Id, byte[] Version, EmployeeCard Employee, bool DatesWereWrong)
    : IRequest<EmployeeDto>;

public sealed class UpdateEmployeeCommandValidator : AbstractValidator<UpdateEmployeeCommand>
{
    public UpdateEmployeeCommandValidator(IValidator<EmployeeCard> card)
    {
        RuleFor(x => x.Version).NotEmpty();
        RuleFor(x => x.Employee).NotNull().SetValidator(card);
    }
}

public sealed class UpdateEmployeeCommandHandler(IEmployeeStore employees)
    : IRequestHandler<UpdateEmployeeCommand, EmployeeDto>
{
    public Task<EmployeeDto> Handle(UpdateEmployeeCommand request, CancellationToken cancellationToken) =>
        employees.UpdateAsync(
            request.Id, request.Version, request.Employee, request.DatesWereWrong, cancellationToken);
}
