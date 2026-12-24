using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

public sealed record GetMeQuery : IRequest<UserDto>;

public sealed class GetMeQueryHandler(IIdentityService identity, ICurrentUser currentUser)
    : IRequestHandler<GetMeQuery, UserDto>
{
    public async Task<UserDto> Handle(GetMeQuery request, CancellationToken cancellationToken) =>
        await identity.FindUserAsync(currentUser.RequiredUserId, cancellationToken)
        ?? throw new UnauthorizedException("Oturum bulunamadı.");
}
