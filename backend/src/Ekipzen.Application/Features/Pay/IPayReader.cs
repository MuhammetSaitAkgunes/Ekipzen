using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Pay;

/// <summary>Puantajın ek kazançlarını hesaplar. Kapanış ve bordro da oranları ve ücreti buradan okur.</summary>
public interface IPayReader
{
    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    Task<EmployeePayDto> OfEmployeeAsync(int employeeId, TimesheetMonth month, CancellationToken cancellationToken);
}
