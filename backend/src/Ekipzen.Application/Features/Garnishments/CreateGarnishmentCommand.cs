using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Garnishments;

/// <param name="EmployeeId">Kaydın sahibi.</param>
/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
/// <param name="Garnishment">Kaydın alanları.</param>
public sealed record CreateGarnishmentCommand(int EmployeeId, Guid RequestId, GarnishmentCard Garnishment)
    : IRequest<GarnishmentDto>;

public sealed class CreateGarnishmentCommandValidator : AbstractValidator<CreateGarnishmentCommand>
{
    public CreateGarnishmentCommandValidator(IValidator<GarnishmentCard> card)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Garnishment).NotNull().SetValidator(card);
    }
}

public sealed class CreateGarnishmentCommandHandler(IGarnishmentStore garnishments)
    : IRequestHandler<CreateGarnishmentCommand, GarnishmentDto>
{
    public Task<GarnishmentDto> Handle(CreateGarnishmentCommand request, CancellationToken cancellationToken) =>
        garnishments.CreateAsync(request.EmployeeId, request.RequestId, request.Garnishment, cancellationToken);
}
