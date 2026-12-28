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

    private static IQueryable<LeaveRequest> Requests(TenantDbContext db, int employeeId, DateOnly after) =>
        db.Set<LeaveRequest>().Where(r => r.EmployeeId == employeeId && r.StartDate > after
            && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved));

    private static IQueryable<LeaveMovement> Manual(TenantDbContext db, int employeeId, DateOnly after) =>
        db.Set<LeaveMovement>().Where(m => m.EmployeeId == employeeId && m.Date > after && m.LeaveRequestId == null);
}
