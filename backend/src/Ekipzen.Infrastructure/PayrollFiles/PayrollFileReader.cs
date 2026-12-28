using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Pay;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.PayrollFiles;

/// <summary>Personel dosyasının satırlarını kurar; bütün firma için üç sorgudur.</summary>
public sealed class PayrollFileReader(
    TenantDbContext db, EmployeeCardMapper cards, WageMapper wages, PayrollStatusMapper statuses) : IPayrollFileReader
{
    public async Task<IReadOnlyList<EmployeeFileRow>> EmployeesOfAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        var people = WorkingIn(month);
        var ids = people.Select(e => e.Id);
        var last = month.Last;
        var employees = await people.AsNoTracking().Include(e => e.PastEmployments)
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
        var wageTerms = (await db.Set<EmployeeWage>().AsNoTracking()
            .Where(w => ids.Contains(w.EmployeeId) && w.EffectiveFrom <= last)
            .ToListAsync(cancellationToken)).ToLookup(w => w.EmployeeId);
        var statusTerms = (await db.Set<EmployeePayrollStatus>().AsNoTracking()
            .Where(s => ids.Contains(s.EmployeeId) && s.EffectiveFrom <= last)
            .ToListAsync(cancellationToken)).ToLookup(s => s.EmployeeId);

        return [.. employees.SelectMany(e => RowsOf(e, month, wageTerms[e.Id], statusTerms[e.Id]))];
    }

    private IQueryable<Employee> WorkingIn(TimesheetMonth month)
    {
        var (first, last) = (month.First, month.Last);
        return db.Set<Employee>().Where(e =>
            (e.HireDate <= last && (e.TerminationDate == null || e.TerminationDate >= first))
            || e.PastEmployments.Any(p => p.HireDate <= last && p.TerminationDate >= first));
    }

    private IEnumerable<EmployeeFileRow> RowsOf(
        Employee employee, TimesheetMonth month, IEnumerable<EmployeeWage> wageTerms, IEnumerable<EmployeePayrollStatus> statusTerms)
    {
        var card = cards.Read(employee);
        var periods = EmploymentPeriod.Of(employee);
        return
            from period in periods
            where period.Start <= month.Last && (period.End is null || period.End >= month.First)
            let wage = wageTerms.InForce(periods, period, month.First)
            let status = statusTerms.InForce(periods, period, month.First)
            select new EmployeeFileRow
            {
                EmployeeId = employee.Id,
                Card = period.Start == employee.HireDate ? card : CardOf(card, employee, period),
                Wage = wage is null ? null : wages.Read(wage),
                Status = status is null ? null : statuses.Read(status),
            };
    }

    /// <summary>Biten dönemin kartı: kimlik ve iletişim bugünkü, iş bilgileri ve tarihler o dönemin.</summary>
    private EmployeeCard CardOf(EmployeeCard card, Employee employee, EmploymentPeriod period)
    {
        var past = cards.Read(employee.PastEmployments.Single(p => p.HireDate == period.Start));
        return card with
        {
            HireDate = past.HireDate,
            TerminationDate = past.TerminationDate,
            TerminationReason = past.TerminationReason,
            JobTitle = past.JobTitle,
            Department = past.Department,
            OccupationCode = past.OccupationCode,
            ContractType = past.ContractType,
            WorkType = past.WorkType,
        };
    }
}
