using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Auth;

/// <summary>Davetteki token kişinin kimlik kanıtıdır; ilk parolasını bununla belirler.</summary>
public sealed record AcceptInviteCommand(string Email, string Token, string Password) : IRequest
{
    public override string ToString() => nameof(AcceptInviteCommand);
}

public sealed class AcceptInviteCommandValidator : AbstractValidator<AcceptInviteCommand>
{
    public AcceptInviteCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.Password).IsPasswordInput();
    }
}

public sealed class AcceptInviteCommandHandler(IInvitationService invitations) : IRequestHandler<AcceptInviteCommand>
{
    public Task Handle(AcceptInviteCommand request, CancellationToken cancellationToken) =>
        invitations.AcceptAsync(request.Email, request.Token, request.Password, cancellationToken);
}
