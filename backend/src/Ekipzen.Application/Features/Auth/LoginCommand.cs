using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResponse>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).IsPasswordInput();
    }
}

public sealed class LoginCommandHandler(IIdentityService identity) : IRequestHandler<LoginCommand, AuthResponse>
{
    public Task<AuthResponse> Handle(LoginCommand request, CancellationToken cancellationToken) =>
        identity.LoginAsync(request.Email, request.Password, cancellationToken);
}
