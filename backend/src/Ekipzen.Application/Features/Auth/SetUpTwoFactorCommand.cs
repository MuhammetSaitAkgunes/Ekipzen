using Ekipzen.Application.Common;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record SetUpTwoFactorCommand : IRequest<TwoFactorSetup>;

public sealed class SetUpTwoFactorCommandHandler(ITwoFactorService twoFactor, ICurrentUser currentUser)
    : IRequestHandler<SetUpTwoFactorCommand, TwoFactorSetup>
{
    public Task<TwoFactorSetup> Handle(SetUpTwoFactorCommand request, CancellationToken cancellationToken) =>
        twoFactor.SetUpAsync(currentUser.RequiredSession, cancellationToken);
}
