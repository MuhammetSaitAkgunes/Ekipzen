using Ekipzen.Domain.Platform;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Access;

/// <param name="Role">Boş bırakılamaz: unutulan rol, varsayılan bir yetkiye dönüşmemeli.</param>
/// <param name="ConsentGivenBy">Müşavir erişimini firma adına yazılı onaylayan kişi.</param>
public sealed record GrantAccessCommand(
    int TenantId, string Name, string Email, AccessRole? Role, string? ConsentGivenBy, DateOnly? ConsentDate)
    : IRequest<GrantAccessResult>;

/// <param name="AccessOpened">Erişim zaten açıksa <c>false</c>.</param>
/// <param name="InvitationSent">Kişinin parolalı hesabı varsa <c>false</c>: davete gerek yoktur.</param>
public sealed record GrantAccessResult(bool AccessOpened, bool InvitationSent);

public sealed class GrantAccessCommandValidator : AbstractValidator<GrantAccessCommand>
{
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    public GrantAccessCommandValidator(TimeProvider clock)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Role).NotNull();

        When(x => x.Role == AccessRole.CompanyAdmin, () =>
        {
            // Yok sayılsaydı operatör, onayı kaydettiğini sanırdı.
            const string message = "Onay yalnız müşavir erişiminde yazılır.";
            RuleFor(x => x.ConsentGivenBy).Null().WithMessage(message);
            RuleFor(x => x.ConsentDate).Null().WithMessage(message);
        }).Otherwise(() =>
        {
            RuleFor(x => x.ConsentGivenBy)
                .NotEmpty().WithMessage("Müşavir erişimini firma adına yazılı onaylayan kişi yazılmalı.")
                .MaximumLength(200);
            RuleFor(x => x.ConsentDate)
                .Must(date => date.GetValueOrDefault() != default).WithMessage("Firmanın onay tarihi yazılmalı.")
                .Must(date => date is null || date <= Today(clock)).WithMessage("Onay tarihi ileride olamaz.");
        });
    }

    /// <summary>Sunucu UTC'de çalışır; gece yarısından sonra bugünün onayı ileride sayılmasın.</summary>
    private static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TurkeyOffset).DateTime);
}

public sealed class GrantAccessCommandHandler(IAccessManager accesses)
    : IRequestHandler<GrantAccessCommand, GrantAccessResult>
{
    public Task<GrantAccessResult> Handle(GrantAccessCommand request, CancellationToken cancellationToken) =>
        accesses.GrantAsync(request, cancellationToken);
}
