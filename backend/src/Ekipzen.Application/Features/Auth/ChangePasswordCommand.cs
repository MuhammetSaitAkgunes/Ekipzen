using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : IRequest<AuthResponse>
{
    public override string ToString() => nameof(ChangePasswordCommand);
}

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).IsPasswordInput();
        RuleFor(x => x.NewPassword).IsPasswordInput()
            .NotEqual(x => x.CurrentPassword).WithMessage("Yeni parola mevcut parolayla aynı olamaz.");
    }
}

public sealed class ChangePasswordCommandHandler(IIdentityService identity, ICurrentUser currentUser)
    : IRequestHandler<ChangePasswordCommand, AuthResponse>
{
    public Task<AuthResponse> Handle(ChangePasswordCommand request, CancellationToken cancellationToken) =>
        identity.ChangePasswordAsync(
            currentUser.RequiredSession, request.CurrentPassword, request.NewPassword, cancellationToken);
}
