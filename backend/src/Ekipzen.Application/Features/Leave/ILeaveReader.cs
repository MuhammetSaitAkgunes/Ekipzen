using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Leave;

public interface ILeaveReader
{
    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    Task<EmployeeLeaveDto> OfEmployeeAsync(int employeeId, CancellationToken cancellationToken);

    Task<PagedResult<CompanyLeaveDto>> ListAsync(ListCompanyLeavesQuery query, CancellationToken cancellationToken);

    Task<PagedResult<LeaveBalanceDto>> BalancesAsync(ListLeaveBalancesQuery query, CancellationToken cancellationToken);
}
