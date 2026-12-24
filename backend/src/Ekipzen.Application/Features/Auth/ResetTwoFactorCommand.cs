using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

/// <summary>Telefonunu kaybeden kişi için operatör isteği.</summary>
public sealed record ResetTwoFactorCommand(string Email) : IRequest;

public sealed class ResetTwoFactorCommandValidator : AbstractValidator<ResetTwoFactorCommand>
{
    public ResetTwoFactorCommandValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

public sealed class ResetTwoFactorCommandHandler(ITwoFactorService twoFactor) : IRequestHandler<ResetTwoFactorCommand>
{
    public Task Handle(ResetTwoFactorCommand request, CancellationToken cancellationToken) =>
        twoFactor.ResetAsync(request.Email, cancellationToken);
}
