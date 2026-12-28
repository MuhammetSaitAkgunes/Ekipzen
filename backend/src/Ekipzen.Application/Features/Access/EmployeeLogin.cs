using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Domain.Platform;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Access;

/// <summary>
/// Adresteki firmanın bir personeline kendi girişini açar ve kapatır. Kişi yalnız o personel kaydının kendisine açık
/// kısmını görür.
/// </summary>
public interface IEmployeeLoginManager
{
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    Task<EmployeeLoginDto> ReadAsync(int employeeId, CancellationToken cancellationToken);

    /// <summary>
    /// Hesabı yoksa davet eder, sonra girişi açar. Aynı adresle yinelenirse ikinci giriş açılmaz, e-posta yeniden gider.
    /// </summary>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    /// <exception cref="ConflictException">
    /// Personel ayrılmış, girişi başka bir adrese açık ya da adres firmada başka bir personelin girişinde.
    /// </exception>
    Task<EmployeeLoginDto> InviteAsync(int employeeId, string email, CancellationToken cancellationToken);

    /// <summary>Kişinin sonraki isteği reddedilir. Açık giriş yoksa bir şey yapmaz.</summary>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    Task<EmployeeLoginDto> CloseAsync(int employeeId, CancellationToken cancellationToken);
}

public enum EmployeeLoginState
{
    /// <summary>Hiç açılmamış ya da firma kapatmış.</summary>
    None,

    Open,

    /// <summary>Kişi ayrıldığı ya da yeniden işe alındığı için kendiliğinden kapandı.</summary>
    Ended,
}

/// <param name="Email">Girişin açıldığı adres, küçük harfle; hiç açılmamışsa ya da kapatılmışsa boş.</param>
/// <param name="OpenedAtUtc">Girişin açıldığı an.</param>
public sealed record EmployeeLoginDto(EmployeeLoginState State, string? Email = null, DateTime? OpenedAtUtc = null)
{
    public override string ToString() => $"{nameof(EmployeeLoginDto)} {State}";
}

public sealed record GetEmployeeLoginQuery(int EmployeeId) : IRequest<EmployeeLoginDto>;

public sealed record InviteEmployeeCommand(int EmployeeId, string? Email) : IRequest<EmployeeLoginDto>
{
    public string? Email { get; } = InputText.Clean(Email);

    public override string ToString() => nameof(InviteEmployeeCommand);
}

public sealed record CloseEmployeeLoginCommand(int EmployeeId) : IRequest<EmployeeLoginDto>;

public sealed class InviteEmployeeCommandValidator : AbstractValidator<InviteEmployeeCommand>
{
    public InviteEmployeeCommandValidator() =>
        RuleFor(x => x.Email).IsAccountAddress().WithName("E-posta");
}

/// <remarks>
/// Müşavir girişi görür ama açıp kapatamaz: kendisi de firmanın yazılı onayıyla girer, firma adına üçüncü bir kişiye kapı
/// açması o onayın dışındadır. Ayrılanın girişi zaten kendiliğinden kapanır.
/// </remarks>
public sealed class EmployeeLoginHandler(IEmployeeLoginManager logins, ICurrentAccess access) :
    IRequestHandler<GetEmployeeLoginQuery, EmployeeLoginDto>,
    IRequestHandler<InviteEmployeeCommand, EmployeeLoginDto>,
    IRequestHandler<CloseEmployeeLoginCommand, EmployeeLoginDto>
{
    public Task<EmployeeLoginDto> Handle(GetEmployeeLoginQuery request, CancellationToken cancellationToken) =>
        logins.ReadAsync(request.EmployeeId, cancellationToken);

    public Task<EmployeeLoginDto> Handle(InviteEmployeeCommand request, CancellationToken cancellationToken)
    {
        RequireCompanyAdmin();
        return logins.InviteAsync(request.EmployeeId, request.Email!, cancellationToken);
    }

    public Task<EmployeeLoginDto> Handle(CloseEmployeeLoginCommand request, CancellationToken cancellationToken)
    {
        RequireCompanyAdmin();
        return logins.CloseAsync(request.EmployeeId, cancellationToken);
    }

    private void RequireCompanyAdmin()
    {
        if (access.Role != AccessRole.CompanyAdmin)
        {
            throw new ForbiddenException(
                "Çalışanın girişini yalnız firmanın yetkilisi açıp kapatabilir.", ErrorCodes.CompanyAdminRequired);
        }
    }
}
