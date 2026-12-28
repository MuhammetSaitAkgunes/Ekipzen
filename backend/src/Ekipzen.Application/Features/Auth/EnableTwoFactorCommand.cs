using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record EnableTwoFactorCommand(string Password, string Code) : IRequest<AuthResponse>
{
    public override string ToString() => nameof(EnableTwoFactorCommand);
}

public sealed class EnableTwoFactorCommandValidator : AbstractValidator<EnableTwoFactorCommand>
{
    public EnableTwoFactorCommandValidator()
    {
        RuleFor(x => x.Password).IsPasswordInput();
        RuleFor(x => x.Code).NotEmpty().IsTwoFactorCode();
    }
}

public sealed class EnableTwoFactorCommandHandler(IIdentityService identity, ICurrentUser currentUser)
    : IRequestHandler<EnableTwoFactorCommand, AuthResponse>
{
    public Task<AuthResponse> Handle(EnableTwoFactorCommand request, CancellationToken cancellationToken) =>
        identity.EnableTwoFactorAsync(
            currentUser.RequiredSession, request.Password, request.Code, cancellationToken);
}
