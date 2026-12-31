using Ekipzen.Domain.Leave;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Leave;

/// <summary>
/// İzin ve defter satırları tarihleriyle çalışma dönemine bağlıdır. Dönemin dışında kalan kayıt bakiyeden sessizce
/// düşerdi; bu yüzden tarih düzeltmesi onu dışarıda bırakamaz. Aynı günde
/// tersi yazılmış defter satırları engel değildir; ayrı günlerdeki çiftin yarısı sonraki döneme kayabilirdi.
/// </summary>
internal static class LeavesOutsideEmployment
{
    /// <param name="db">Personelin satırı kilitliyken çağrılır.</param>
    /// <param name="employeeId">Tarihi düzeltilen kişi.</param>
    /// <param name="after">Önceki dönemin son günü; eski dönemlerin kayıtları aranmaz.</param>
    /// <param name="start">Dönemin yeni ilk günü.</param>
    /// <param name="end">Yeni son çalışma günü; süren dönemde boş.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    public static async Task<bool> AnyLeaveOutsideAsync(
        this TenantDbContext db, int employeeId, DateOnly? after, DateOnly start, DateOnly? end,
        CancellationToken cancellationToken)
    {
        var (first, last) = (after ?? DateOnly.MinValue, end ?? DateOnly.MaxValue);
        return await Requests(db, employeeId, first).AnyAsync(r => r.StartDate < start || r.EndDate > last, cancellationToken)
            || await Manual(db, employeeId, first)
                .Where(m => m.Date < start || m.Date > last)
                .GroupBy(m => m.Date)
                .AnyAsync(day => day.Sum(m => m.Days) != 0, cancellationToken);
    }

    /// <summary>
    /// Kişilerin izin ya da defter kaydı olan en geç günü. Birçok kişiye birden ayrılış yazılırken, bundan önceki bir
    /// ayrılış kaydı dönemin dışında bırakırdı.
    /// </summary>
    public static async Task<IReadOnlyDictionary<int, DateOnly>> LastLeaveDaysAsync(
        this TenantDbContext db, IReadOnlyCollection<int> employeeIds, CancellationToken cancellationToken)
    {
        var requests = await db.Set<LeaveRequest>()
            .Where(r => EF.Parameter(employeeIds).Contains(r.EmployeeId)
                && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved))
            .GroupBy(r => r.EmployeeId).Select(g => new { Id = g.Key, Day = g.Max(r => r.EndDate) }).ToListAsync(cancellationToken);
        var manual = await db.Set<LeaveMovement>()
            .Where(m => EF.Parameter(employeeIds).Contains(m.EmployeeId) && m.LeaveRequestId == null)
            .GroupBy(m => new { m.EmployeeId, m.Date }).Where(day => day.Sum(m => m.Days) != 0)
            .Select(day => new { Id = day.Key.EmployeeId, Day = day.Key.Date }).ToListAsync(cancellationToken);
        return requests.Concat(manual).GroupBy(last => last.Id).ToDictionary(g => g.Key, g => g.Max(last => last.Day));
    }

    private static IQueryable<LeaveRequest> Requests(TenantDbContext db, int employeeId, DateOnly after) =>
        db.Set<LeaveRequest>().Where(r => r.EmployeeId == employeeId && r.StartDate > after
            && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved));

    private static IQueryable<LeaveMovement> Manual(TenantDbContext db, int employeeId, DateOnly after) =>
        db.Set<LeaveMovement>().Where(m => m.EmployeeId == employeeId && m.Date > after && m.LeaveRequestId == null);
}
