using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record RefreshCommand(string RefreshToken) : IRequest<AuthResponse>
{
    public override string ToString() => nameof(RefreshCommand);
}

public sealed class RefreshCommandValidator : AbstractValidator<RefreshCommand>
{
    public RefreshCommandValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(256);
}

public sealed class RefreshCommandHandler(IIdentityService identity) : IRequestHandler<RefreshCommand, AuthResponse>
{
    public Task<AuthResponse> Handle(RefreshCommand request, CancellationToken cancellationToken) =>
        identity.RefreshAsync(request.RefreshToken, cancellationToken);
}
