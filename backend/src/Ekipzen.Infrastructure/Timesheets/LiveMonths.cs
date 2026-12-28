using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Timesheets;

/// <summary>
/// Kapanmamış ayın hesabı; her okumada yeniden yapılır. Bütün firma için de tek kişi için de aynı beş sorgudur. Sorgular
/// ayrı ayrı okunduğu için ayı donduran işlem, okurken ayın yazmalarını durdurur (<see cref="Closing.MonthLock"/>).
/// </summary>
public sealed class LiveMonths(TenantDbContext db, TimesheetMapper mapper)
{
    /// <summary>O ay en az bir gün çalışan herkes, ada göre.</summary>
    public Task<List<LiveMonth>> OfCompanyAsync(TimesheetMonth month, CancellationToken cancellationToken) =>
        ReadAsync(month, db.Set<Employee>().WorkingIn(month), cancellationToken);

    /// <returns>Personel bu firmada yoksa <c>null</c>.</returns>
    public async Task<LiveMonth?> OfEmployeeAsync(int employeeId, TimesheetMonth month, CancellationToken cancellationToken) =>
        (await ReadAsync(month, db.Set<Employee>().Where(e => e.Id == employeeId), cancellationToken)).SingleOrDefault();

    private async Task<List<LiveMonth>> ReadAsync(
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

        return employees.ConvertAll(e => Calculate(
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

    private LiveMonth Calculate(
        TimesheetMonth month, Employee employee, WorkSchedule schedule, List<LeaveRequest> leaves, List<TimesheetEntry> entries,
        int earlierOvertime)
    {
        var shown = entries.ConvertAll(mapper.ToDto);
        var periods = EmploymentPeriod.Of(employee);
        var result = EmployeeMonth.Calculate(month, new MonthSources(
            periods, schedule, leaves.ConvertAll(mapper.ToSource), shown.ConvertAll(TimesheetMapper.ToSource), earlierOvertime));
        return new LiveMonth(employee, periods, result, schedule, shown, leaves);
    }
}

internal static class WorkingInMonth
{
    /// <summary>Kartına göre o ay en az bir gün çalışanlar.</summary>
    public static IQueryable<Employee> WorkingIn(this IQueryable<Employee> employees, TimesheetMonth month)
    {
        var (first, last) = (month.First, month.Last);
        return employees.Where(e =>
            (e.HireDate <= last && (e.TerminationDate == null || e.TerminationDate >= first))
            || e.PastEmployments.Any(p => p.HireDate <= last && p.TerminationDate >= first));
    }
}

/// <param name="Employee">Önceki dönemleriyle okunmuş kart.</param>
/// <param name="Periods">Kişinin bütün çalışma dönemleri; ayda çalışılanlar <see cref="EmployeeMonth.Periods"/> içindedir.</param>
/// <param name="Result">Ayın hesabı.</param>
/// <param name="Schedule">Çalışma düzeni.</param>
/// <param name="Entries">Aya değen, geri alınmamış puantaj kayıtları.</param>
/// <param name="Leaves">Aya değen bekleyen ve onaylı izinler.</param>
public sealed record LiveMonth(
    Employee Employee, IReadOnlyList<EmploymentPeriod> Periods, EmployeeMonth Result, WorkSchedule Schedule,
    List<TimesheetEntryDto> Entries, List<LeaveRequest> Leaves)
{
    public override string ToString() => nameof(LiveMonth);
}
