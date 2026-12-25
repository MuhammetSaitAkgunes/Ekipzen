using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Garnishments;

/// <param name="EmployeeId">Kaydın sahibi.</param>
/// <param name="Id">Düzeltilen kayıt.</param>
/// <param name="Version">Kaydın okunduğu andaki sürümü; arada değiştiyse düzeltme reddedilir.</param>
/// <param name="Garnishment">Kaydın yeni hali.</param>
public sealed record UpdateGarnishmentCommand(int EmployeeId, int Id, byte[] Version, GarnishmentCard Garnishment)
    : IRequest<GarnishmentDto>;

public sealed class UpdateGarnishmentCommandValidator : AbstractValidator<UpdateGarnishmentCommand>
{
    public UpdateGarnishmentCommandValidator(IValidator<GarnishmentCard> card)
    {
        RuleFor(x => x.Version).NotEmpty();
        RuleFor(x => x.Garnishment).NotNull().SetValidator(card);
    }
}

public sealed class UpdateGarnishmentCommandHandler(IGarnishmentStore garnishments)
    : IRequestHandler<UpdateGarnishmentCommand, GarnishmentDto>
{
    public Task<GarnishmentDto> Handle(UpdateGarnishmentCommand request, CancellationToken cancellationToken) =>
        garnishments.UpdateAsync(
            request.EmployeeId, request.Id, request.Version, request.Garnishment, cancellationToken);
}
