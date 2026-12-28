using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Leave;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Timesheets;

/// <summary>Ayı her okumada yeniden hesaplar; bütün firma için de tek kişi için de aynı beş sorgudur.</summary>
public sealed class TimesheetReader(TenantDbContext db, TimesheetMapper mapper, LeaveMapper leaveMapper) : ITimesheetReader
{
    /// <remarks>Belirsiz kalanlar ancak hesaplanınca bilindiği için sayfa, bütün firma hesaplandıktan sonra kesilir.</remarks>
    public async Task<CompanyTimesheetDto> OfCompanyAsync(GetCompanyTimesheetQuery query, CancellationToken cancellationToken)
    {
        var month = new TimesheetMonth(query.Year, query.Month);
        var people = await ReadAsync(month, WorkingIn(month), cancellationToken);
        var unclear = people.FindAll(p => p.Issues.Any(i => i.IsUnclear));
        var listed = query.OnlyUnclear ? unclear : people;

        return new CompanyTimesheetDto(
            month.Year, month.Month,
            [.. HolidayCalendar.OfYear(month.Year).Where(h => h.Date.Month == month.Month)],
            unclear.Count,
            new PagedResult<TimesheetRowDto>(
                [.. listed.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(p =>
                    new TimesheetRowDto(p.EmployeeId, p.FirstName, p.LastName, p.Days, p.Totals, p.Issues))],
                listed.Count, query.Page, query.PageSize));
    }

    public async Task<EmployeeTimesheetDto> OfEmployeeAsync(
        int employeeId, TimesheetMonth month, CancellationToken cancellationToken) =>
        (await ReadAsync(month, db.Set<Employee>().Where(e => e.Id == employeeId), cancellationToken)).SingleOrDefault()
        ?? throw new NotFoundException("Personel bulunamadı.");

    private IQueryable<Employee> WorkingIn(TimesheetMonth month)
    {
        var (first, last) = (month.First, month.Last);
        return db.Set<Employee>().Where(e =>
            (e.HireDate <= last && (e.TerminationDate == null || e.TerminationDate >= first))
            || e.PastEmployments.Any(p => p.HireDate <= last && p.TerminationDate >= first));
    }

    private async Task<List<EmployeeTimesheetDto>> ReadAsync(
        TimesheetMonth month, IQueryable<Employee> people, CancellationToken cancellationToken)
    {
        var ids = people.Select(e => e.Id);
        var employees = await people.AsNoTracking().Include(e => e.PastEmployments)
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
        var patterns = (await db.Set<WorkPattern>().AsNoTracking().Include(p => p.Days)
            .Where(p => p.EmployeeId == null || ids.Contains(p.EmployeeId.Value))
            .ToListAsync(cancellationToken)).ToLookup(p => p.EmployeeId);
        var leaves = (await LeavesIn(month, ids).ToListAsync(cancellationToken)).ToLookup(r => r.EmployeeId);
        var entries = (await EntriesIn(month, ids).ToListAsync(cancellationToken)).ToLookup(e => e.EmployeeId);
        var overtime = await ReadEarlierOvertimeAsync(month, ids, cancellationToken);

        return employees.ConvertAll(e => ToDto(
            month, e, new WorkSchedule(patterns[null].Concat(patterns[e.Id]), e.Id), [.. leaves[e.Id]], [.. entries[e.Id]],
            overtime.GetValueOrDefault(e.Id)));
    }

    private IQueryable<LeaveRequest> LeavesIn(TimesheetMonth month, IQueryable<int> employeeIds)
    {
        var (first, last) = (month.First, month.Last);
        return db.Set<LeaveRequest>().AsNoTracking()
            .Where(r => employeeIds.Contains(r.EmployeeId) && r.StartDate <= last && r.EndDate >= first
                && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved))
            .OrderBy(r => r.StartDate);
    }

    private IQueryable<TimesheetEntry> EntriesIn(TimesheetMonth month, IQueryable<int> employeeIds)
    {
        var (first, last) = (month.First, month.Last);
        return db.Set<TimesheetEntry>().AsNoTracking()
            .Where(e => employeeIds.Contains(e.EmployeeId) && e.WithdrawnAtUtc == null && e.StartDate <= last && e.EndDate >= first)
            .OrderBy(e => e.StartDate).ThenBy(e => e.Id);
    }

    /// <summary>Yılın bu aydan önceki fazla çalışması; yıllık sınırın uyarısı için.</summary>
    private Task<Dictionary<int, int>> ReadEarlierOvertimeAsync(
        TimesheetMonth month, IQueryable<int> employeeIds, CancellationToken cancellationToken)
    {
        var (yearStart, first) = (new DateOnly(month.Year, 1, 1), month.First);
        return db.Set<TimesheetEntry>()
            .Where(e => employeeIds.Contains(e.EmployeeId) && e.WithdrawnAtUtc == null
                && e.Kind == TimesheetEntryKind.Overtime && e.StartDate >= yearStart && e.StartDate < first)
            .GroupBy(e => e.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, Minutes = g.Sum(e => e.Minutes ?? 0) })
            .ToDictionaryAsync(g => g.EmployeeId, g => g.Minutes, cancellationToken);
    }

    private EmployeeTimesheetDto ToDto(
        TimesheetMonth month, Employee employee, WorkSchedule schedule, List<LeaveRequest> leaves, List<TimesheetEntry> entries,
        int earlierOvertime)
    {
        var shown = entries.ConvertAll(mapper.ToDto);
        var result = EmployeeMonth.Calculate(month, new MonthSources(
            EmploymentPeriod.Of(employee), schedule, leaves.ConvertAll(mapper.ToSource), shown.ConvertAll(TimesheetMapper.ToSource),
            IsPartTime(employee, month), earlierOvertime));
        var leaveDays = new LeaveDays(schedule);

        return new EmployeeTimesheetDto(
            employee.Id, employee.FirstName, employee.LastName,
            [.. result.Days.Select(d => new TimesheetDayDto(
                d.Date, d.Kind, d.Holiday?.Name, d.Leave?.Code, d.Reason?.Name, d.WorkedMinutes))],
            result.Totals,
            [.. result.Issues.Select(i => new TimesheetIssueDto(i.Kind, i.IsUnclear, i.Date, i.EntryId))],
            shown,
            leaves.ConvertAll(l => leaveMapper.ToDto(l, leaveDays)));
    }

    private static bool IsPartTime(Employee employee, TimesheetMonth month) =>
        (employee.WorkType == WorkType.PartTime && employee.HireDate <= month.Last
            && (employee.TerminationDate is null || employee.TerminationDate >= month.First))
        || employee.PastEmployments.Any(p =>
            p.WorkType == WorkType.PartTime && p.HireDate <= month.Last && p.TerminationDate >= month.First);
}
