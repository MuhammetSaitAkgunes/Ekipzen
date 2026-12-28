using Ekipzen.Application.Features.Auth;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Tenancy;

/// <param name="DatabaseName">Panelden açılmış boş veritabanı. Uygulama veritabanı oluşturmaz.</param>
public sealed record ProvisionTenantCommand(
    string CompanyName, string DatabaseName, string AdminName, string AdminEmail) : IRequest<ProvisionTenantResult>;

/// <param name="InvitationSent">Yetkilinin parolalı hesabı zaten varsa <c>false</c>: davete gerek yoktur.</param>
public sealed record ProvisionTenantResult(int TenantId, bool InvitationSent);

public sealed class ProvisionTenantCommandValidator : AbstractValidator<ProvisionTenantCommand>
{
    private static readonly string[] SystemDatabases = ["master", "model", "msdb", "tempdb"];

    public ProvisionTenantCommandValidator()
    {
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AdminName).NotEmpty().MaximumLength(128);
        RuleFor(x => x.AdminEmail).IsAccountAddress();

        RuleFor(x => x.DatabaseName)
            .NotEmpty()
            .Matches(@"\A[A-Za-z0-9_-]{1,128}\z")
            .WithMessage("Veritabanı adı yalnız İngilizce harf, rakam, alt çizgi ve tire içerebilir (en çok 128 karakter).")
            .Must(name => !SystemDatabases.Contains(name, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SQL Server'ın sistem veritabanına firma kurulamaz.");
    }
}

public sealed class ProvisionTenantCommandHandler(ITenantProvisioner provisioner)
    : IRequestHandler<ProvisionTenantCommand, ProvisionTenantResult>
{
    public Task<ProvisionTenantResult> Handle(ProvisionTenantCommand request, CancellationToken cancellationToken) =>
        provisioner.ProvisionAsync(request, cancellationToken);
}
