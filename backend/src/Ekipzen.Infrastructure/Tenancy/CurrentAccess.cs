using Ekipzen.Application.Common;
using Ekipzen.Domain.Platform;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>Yalnız <see cref="TenantAccessGate"/> doldurur.</summary>
public sealed class CurrentAccess : ICurrentAccess
{
    private (string CompanyName, AccessRole Role)? _entered;

    public string CompanyName => Entered.CompanyName;

    public AccessRole Role => Entered.Role;

    private (string CompanyName, AccessRole Role) Entered =>
        _entered ?? throw new InvalidOperationException("İstek erişim kapısından geçmedi; firmadaki rol belli değil.");

    public void Enter(string companyName, AccessRole role) => _entered = (companyName, role);
}
