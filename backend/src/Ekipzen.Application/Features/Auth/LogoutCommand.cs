using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record LogoutCommand(string RefreshToken) : IRequest
{
    public override string ToString() => nameof(LogoutCommand);
}

public sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(256);
}

public sealed class LogoutCommandHandler(IIdentityService identity) : IRequestHandler<LogoutCommand>
{
    public Task Handle(LogoutCommand request, CancellationToken cancellationToken) =>
        identity.LogoutAsync(request.RefreshToken, cancellationToken);
}
