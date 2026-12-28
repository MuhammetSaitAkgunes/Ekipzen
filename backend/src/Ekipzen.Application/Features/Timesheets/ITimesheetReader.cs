using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Timesheets;

public interface ITimesheetReader
{
    Task<CompanyTimesheetDto> OfCompanyAsync(GetCompanyTimesheetQuery query, CancellationToken cancellationToken);

    /// <summary>Kişi o ay hiç çalışmadıysa günlerinin hepsi çalışma döneminin dışındadır.</summary>
    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    Task<EmployeeTimesheetDto> OfEmployeeAsync(int employeeId, TimesheetMonth month, CancellationToken cancellationToken);
}
