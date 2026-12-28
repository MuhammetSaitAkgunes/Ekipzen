using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record ResetPasswordCommand(string Email, string Token, string NewPassword) : IRequest
{
    public override string ToString() => nameof(ResetPasswordCommand);
}

public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.NewPassword).IsPasswordInput();
    }
}

public sealed class ResetPasswordCommandHandler(IPasswordResetService passwordReset) : IRequestHandler<ResetPasswordCommand>
{
    public Task Handle(ResetPasswordCommand request, CancellationToken cancellationToken) =>
        passwordReset.ResetAsync(request.Email, request.Token, request.NewPassword, cancellationToken);
}
