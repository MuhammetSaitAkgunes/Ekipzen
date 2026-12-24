using MediatR;

namespace Ekipzen.Application.Features.Tenancy;

public sealed record UpgradeTenantsCommand : IRequest<UpgradeTenantsResult>;

/// <param name="Completed">Güncellenemeyen firma kalmadı.</param>
public sealed record UpgradeTenantsResult(bool Completed, IReadOnlyList<TenantUpgradeDto> Companies);

/// <param name="AppliedMigrations">Bu istekte uygulananlar; hata verenden önce uygulananlar da buradadır.</param>
/// <param name="Reason">Firma güncellenmediyse nedeni. Yalnız operatör görür; firmanın verisinden bir şey taşımaz.</param>
public sealed record TenantUpgradeDto(
    int Id, string Name, TenantUpgradeOutcome Outcome, IReadOnlyList<string> AppliedMigrations, string? Reason);

public enum TenantUpgradeOutcome
{
    Upgraded,

    AlreadyCurrent,

    /// <summary>Firma açık değil: kurulumu yarım ya da bakımda. Dokunulmadı.</summary>
    Skipped,

    Failed,
}

public sealed class UpgradeTenantsCommandHandler(ITenantUpgrader upgrader)
    : IRequestHandler<UpgradeTenantsCommand, UpgradeTenantsResult>
{
    public Task<UpgradeTenantsResult> Handle(UpgradeTenantsCommand request, CancellationToken cancellationToken) =>
        upgrader.UpgradeAllAsync(cancellationToken);
}
