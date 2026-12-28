using Ekipzen.Application.Common;
using Ekipzen.Domain.Platform;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>Yalnız <see cref="TenantAccessGate"/> doldurur.</summary>
public sealed class CurrentAccess : ICurrentAccess, ICurrentEmployee
{
    private (string CompanyName, AccessRole Role, int? EmployeeId)? _entered;

    public string CompanyName => Entered.CompanyName;

    public AccessRole Role => Entered.Role;

    int ICurrentEmployee.Id => Entered.EmployeeId
        ?? throw new InvalidOperationException("İstek çalışanın kendi girişinden gelmedi; hangi personel olduğu belli değil.");

    private (string CompanyName, AccessRole Role, int? EmployeeId) Entered =>
        _entered ?? throw new InvalidOperationException("İstek erişim kapısından geçmedi; firmadaki rol belli değil.");

    public void Enter(string companyName, AccessRole role, int? employeeId) => _entered = (companyName, role, employeeId);
}
