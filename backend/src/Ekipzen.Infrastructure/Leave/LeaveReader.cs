using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Leave;

public sealed class LeaveReader(TenantDbContext db, LeaveMapper mapper, TimeProvider clock) : ILeaveReader
{
    private DateOnly Today => clock.TodayInTurkey();

    public async Task<EmployeeLeaveDto> OfEmployeeAsync(int employeeId, CancellationToken cancellationToken)
    {
        var employee = await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
            ?? throw new NotFoundException("Personel bulunamadı.");
        var movements = await db.Set<LeaveMovement>().AsNoTracking()
            .Where(m => m.EmployeeId == employeeId).ToListAsync(cancellationToken);
        var requests = await db.Set<LeaveRequest>().AsNoTracking()
            .Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.StartDate).ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);
        var patterns = await ReadPatternsAsync([employeeId], cancellationToken);
        var days = DaysOf(employeeId, patterns);

        return new EmployeeLeaveDto(
            [.. EmploymentPeriod.Of(employee).Reverse().Select(p => ToDto(LeaveAccount.Open(p, employee.BirthDate, movements, Today), employee))],
            requests.ConvertAll(r => mapper.ToDto(r, days)));
    }

    public async Task<PagedResult<CompanyLeaveDto>> ListAsync(ListCompanyLeavesQuery query, CancellationToken cancellationToken)
    {
        var requests = db.Set<LeaveRequest>().AsNoTracking().Where(r => query.Status == null || r.Status == query.Status);
        var total = await requests.CountAsync(cancellationToken);
        var page = await requests
            .Include(r => r.Employee)
            .OrderByDescending(r => r.StartDate).ThenByDescending(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        var patterns = await ReadPatternsAsync(page.Select(r => r.EmployeeId), cancellationToken);
        return new PagedResult<CompanyLeaveDto>(
            page.ConvertAll(r => new CompanyLeaveDto(
                r.EmployeeId, r.Employee!.FirstName, r.Employee.LastName, mapper.ToDto(r, DaysOf(r.EmployeeId, patterns)))),
            total, query.Page, query.PageSize);
    }

    public async Task<PagedResult<LeaveBalanceDto>> BalancesAsync(
        ListLeaveBalancesQuery query, CancellationToken cancellationToken)
    {
        var working = db.Set<Employee>().AsNoTracking().Where(e => e.TerminationDate == null);
        var total = await working.CountAsync(cancellationToken);
        var employees = await working
            .Include(e => e.PastEmployments)
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        var ids = employees.ConvertAll(e => e.Id);
        var movements = (await db.Set<LeaveMovement>().AsNoTracking()
            .Where(m => ids.Contains(m.EmployeeId)).ToListAsync(cancellationToken)).ToLookup(m => m.EmployeeId);
        var pending = (await db.Set<LeaveRequest>().AsNoTracking()
            .Where(r => ids.Contains(r.EmployeeId) && r.IsAnnual && r.Status == LeaveRequestStatus.Pending)
            .ToListAsync(cancellationToken)).ToLookup(r => r.EmployeeId);
        var patterns = await ReadPatternsAsync(ids, cancellationToken);

        return new PagedResult<LeaveBalanceDto>(
            employees.ConvertAll(e => ToBalance(e, movements[e.Id], pending[e.Id], DaysOf(e.Id, patterns))), total, query.Page, query.PageSize);
    }

    private LeaveBalanceDto ToBalance(
        Employee employee, IEnumerable<LeaveMovement> movements, IEnumerable<LeaveRequest> pending, LeaveDays days)
    {
        var account = LeaveAccount.Open(EmploymentPeriod.Of(employee)[^1], employee.BirthDate, movements, Today);
        var annual = LeaveCatalog.Find(LeaveCatalog.AnnualCode)!;
        return new LeaveBalanceDto(
            employee.Id, employee.FirstName, employee.LastName, employee.HireDate, account.AvailableOn(Today),
            pending.Sum(r => days.Count(annual, r.StartDate, r.EndDate) ?? 0), LacksOpening(account, employee));
    }

    private LeaveAccountDto ToDto(LeaveAccount account, Employee employee) => new(
        account.Period.Start, account.Period.End, account.AvailableOn(account.Period.End ?? Today),
        LacksOpening(account, employee), [.. account.Entries.Select(mapper.ToDto)]);

    private static bool LacksOpening(LeaveAccount account, Employee employee) =>
        account.LacksOpening(DateOnly.FromDateTime(employee.CreatedAtUtc));

    private static LeaveDays DaysOf(int employeeId, List<WorkPattern> patterns) => new(new WorkSchedule(patterns, employeeId));

    private Task<List<WorkPattern>> ReadPatternsAsync(IEnumerable<int> employeeIds, CancellationToken cancellationToken) =>
        db.Set<WorkPattern>().AsNoTracking().Include(p => p.Days)
            .Where(p => p.EmployeeId == null || employeeIds.Contains(p.EmployeeId.Value)).ToListAsync(cancellationToken);
}
