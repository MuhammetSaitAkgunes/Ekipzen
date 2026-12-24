using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record ForgotPasswordCommand(string Email) : IRequest;

public sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

public sealed class ForgotPasswordCommandHandler(IPasswordResetService passwordReset)
    : IRequestHandler<ForgotPasswordCommand>
{
    public Task Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        passwordReset.Request(request.Email);
        return Task.CompletedTask;
    }
}
