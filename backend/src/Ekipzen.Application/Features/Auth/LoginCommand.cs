using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

/// <param name="Code">
/// Doğrulama uygulamasındaki kod. İlk istekte boş bırakılabilir; gerekiyorsa yanıt bunu söyler ve
/// aynı istek kodla yinelenir.
/// </param>
public sealed record LoginCommand(string Email, string Password, string? Code = null) : IRequest<AuthResponse>
{
    public override string ToString() => nameof(LoginCommand);
}

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).IsPasswordInput();
        RuleFor(x => x.Code).IsTwoFactorCode();
    }
}

public sealed class LoginCommandHandler(IIdentityService identity) : IRequestHandler<LoginCommand, AuthResponse>
{
    public Task<AuthResponse> Handle(LoginCommand request, CancellationToken cancellationToken) =>
        identity.LoginAsync(request.Email, request.Password, request.Code, cancellationToken);
}
