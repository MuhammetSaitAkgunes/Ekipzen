using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Pay;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Infrastructure.Timesheets;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.PayrollFiles;

/// <summary>Dosyaların satırlarını kurar. Sorgu sayısı kişi sayısıyla artmaz.</summary>
public sealed class PayrollFileReader(
    TenantDbContext db, EmployeeCardMapper cards, WageMapper wages, PayrollStatusMapper statuses,
    IClosedMonthReader closedMonths) : IPayrollFileReader
{
    public async Task<IReadOnlyList<EmployeeFileRow>> EmployeesOfAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        var people = db.Set<Employee>().WorkingIn(month);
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

    public async Task<ClosedMonthRows?> FindClosedMonthAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        if (await closedMonths.FindAsync(month, cancellationToken) is not { } closed)
        {
            return null;
        }

        var ids = closed.Employments.Select(e => e.EmployeeId).Distinct().ToList();
        var people = (await db.Set<Employee>().AsNoTracking().Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken))
            .ToDictionary(e => e.Id, cards.Read);
        return new ClosedMonthRows(
            closed.ClosingId, DateTime.SpecifyKind(closed.ClosedAtUtc, DateTimeKind.Utc),
            [.. closed.Employments.Select(e => RowOf(e, people[e.EmployeeId]))]);
    }

    private static TimesheetFileRow RowOf(ClosedEmployment employment, EmployeeCard card)
    {
        var status = new PayrollStatusValues(
            employment.Insurance, employment.Incentive, employment.Disability, employment.AppliesMinimumWageExemption);
        return new TimesheetFileRow
        {
            EmployeeId = employment.EmployeeId,
            Card = new EmployeeCard
            {
                FirstName = card.FirstName,
                LastName = card.LastName,
                NationalId = card.NationalId,
                HireDate = employment.HiredOn,
                TerminationDate = employment.LeftOn,
                TerminationReason = employment.TerminationReason,
                WorkType = employment.WorkType,
            },
            Days = employment.Days,
            Totals = employment.Totals,
            ExtraPay = employment.ExtraPay,
            Wage = employment.Wage,
            Status = status == new PayrollStatusValues(null, null, null, null) ? null : status,
        };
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
