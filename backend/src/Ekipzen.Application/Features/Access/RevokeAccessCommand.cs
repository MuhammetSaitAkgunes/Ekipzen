using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Access;

public sealed record RevokeAccessCommand(int TenantId, string Email) : IRequest;

public sealed class RevokeAccessCommandValidator : AbstractValidator<RevokeAccessCommand>
{
    public RevokeAccessCommandValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

public sealed class RevokeAccessCommandHandler(IAccessManager accesses) : IRequestHandler<RevokeAccessCommand>
{
    public Task Handle(RevokeAccessCommand request, CancellationToken cancellationToken) =>
        accesses.RevokeAsync(request, cancellationToken);
}
