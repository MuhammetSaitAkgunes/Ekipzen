using System.Globalization;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Ekipzen.Infrastructure.Closing;

/// <summary>
/// Kapalı ayı değiştirecek kaydı reddeder. <see cref="TenantDbContext"/> her kaydetmeden önce çağırır: ayı etkileyen bir
/// satırı yazan yol, bu denetimi unutamaz.
/// </summary>
/// <remarks>
/// Kural: tarihli kayıt (puantaj, izin) kapalı aya hiç yazılamaz. Bir günden sonrakine kadar süren kayıt (düzen, hesap
/// kuralı, ücret, sigorta durumu) kapalı bir ayda da geçerli olacaksa yazılamaz; kişininki, kişi o ayda donmuşsa. Kartın
/// tarihleri, kapalı ayda çalışılan günleri ve o aydaki giriş ile çıkışı değiştiremez. Yeni eklenen personel engellenmez: özlük kaydı kapanışı
/// beklemez, donmuş ayda olmadığı kapanış ekranında ve kişinin sayfasında yazar. Kartın tarihsiz çalışma şekli ve ayrılış
/// nedeni de engellenmez, donmuş ay eski haliyle kalır.
/// </remarks>
internal static class ClosedMonthGuard
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    /// <summary>Ayın hesabının okuduğu satırlar. Bunlara yazan her işlem kapanışı bekler.</summary>
    private static bool AffectsMonths(EntityEntry entry) =>
        entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
        && entry.Entity is Employee or PastEmployment or TimesheetEntry or LeaveRequest or WorkPattern or WorkPatternDay or IPayTerm;

    public static bool HasMonthChanges(this ChangeTracker changes) => changes.Entries().Any(AffectsMonths);

    /// <summary>Ay kilidi alındıktan sonra çağrılır; arada ay kapanamaz.</summary>
    /// <exception cref="ConflictException">Değişiklik kapalı bir ayı değiştirirdi.</exception>
    public static async Task EnsureMonthsOpenAsync(this TenantDbContext db, CancellationToken cancellationToken)
    {
        var changes = db.ChangeTracker.Entries().Where(AffectsMonths).ToList();
        var closed = await db.Set<MonthClosing>().Where(c => c.ReopenedAtUtc == null)
            .OrderBy(c => c.Month).Select(c => new ClosedPeriod(c.Id, c.Month)).ToListAsync(cancellationToken);
        if (closed.Count == 0)
        {
            return;
        }

        List<ClosedPeriod> affected =
        [
            .. DatedRanges(changes).SelectMany(range => closed.Where(c => c.Overlaps(range.First, range.Last))),
            .. await AffectedByTermsAsync(db, changes, closed, cancellationToken),
            .. await AffectedByCardAsync(db, changes, closed, cancellationToken),
        ];
        if (affected.Count > 0)
        {
            throw Closed(affected);
        }
    }

    private static IEnumerable<(DateOnly First, DateOnly Last)> DatedRanges(IEnumerable<EntityEntry> changes) =>
        changes.Select(change => change.Entity switch
        {
            TimesheetEntry entry => (entry.StartDate, entry.EndDate),
            LeaveRequest leave => (leave.StartDate, leave.EndDate),
            _ => ((DateOnly, DateOnly)?)null,
        }).OfType<(DateOnly, DateOnly)>();

    /// <summary>Süren kayıt, aynı sahibin bir sonraki kaydına kadarki ayları değiştirir.</summary>
    private static async Task<List<ClosedPeriod>> AffectedByTermsAsync(
        TenantDbContext db, IEnumerable<EntityEntry> changes, List<ClosedPeriod> closed, CancellationToken cancellationToken)
    {
        // Bir işlem en çok bir süren kayıt yazar; Excel aktarımının durumları yeni personelindir, donmuş ayda zaten yoktur.
        var affected = new List<ClosedPeriod>();
        foreach (var term in changes.Where(c => !BelongsToNewEmployee(c)).Select(c => TermOf(db, c.Entity)).OfType<Term>())
        {
            var reached = closed.FindAll(c => c.Overlaps(term.From, DateOnly.MaxValue));
            if (reached.Count == 0)
            {
                continue;
            }

            if (await term.LaterStarts.Where(from => from > term.From).MinAsync(from => (DateOnly?)from, cancellationToken) is { } next)
            {
                reached = reached.FindAll(c => c.Overlaps(term.From, next.AddDays(-1)));
            }

            affected.AddRange(term.EmployeeId is { } id ? await FrozenInAsync(db, id, reached, cancellationToken) : reached);
        }

        return affected;
    }

    private static Term? TermOf(TenantDbContext db, object entity) => entity switch
    {
        WorkPattern p => new(p.EmployeeId, p.EffectiveFrom, db.Set<WorkPattern>()
            .Where(o => o.EmployeeId == p.EmployeeId).Select(o => o.EffectiveFrom)),
        PayRule r => new(r.EmployeeId, r.EffectiveFrom, db.Set<PayRule>()
            .Where(o => o.EmployeeId == r.EmployeeId).Select(o => o.EffectiveFrom)),
        EmployeeWage w => new(w.EmployeeId, w.EffectiveFrom, db.Set<EmployeeWage>()
            .Where(o => o.EmployeeId == w.EmployeeId).Select(o => o.EffectiveFrom)),
        EmployeePayrollStatus s => new(s.EmployeeId, s.EffectiveFrom, db.Set<EmployeePayrollStatus>()
            .Where(o => o.EmployeeId == s.EmployeeId).Select(o => o.EffectiveFrom)),
        IPayTerm other => throw new InvalidOperationException($"{other.GetType().Name} kapalı aylara karşı denetlenmiyor."),
        _ => null,
    };

    private static bool BelongsToNewEmployee(EntityEntry change) =>
        change.Entity is EmployeePayrollStatus { Employee: { } employee }
        && change.Context.Entry(employee).State == EntityState.Added;

    /// <summary>Tarih düzeltmesi ya da yeniden işe alma, kapalı ayda çalışılan günleri, girişi ya da çıkışı değiştiriyor mu?</summary>
    private static async Task<List<ClosedPeriod>> AffectedByCardAsync(
        TenantDbContext db, List<EntityEntry> changes, List<ClosedPeriod> closed, CancellationToken cancellationToken)
    {
        if (changes.Find(c => c is { Entity: Employee, State: EntityState.Modified }) is not { Entity: Employee employee } card)
        {
            return [];
        }

        Worked before = new(
            (DateOnly)card.OriginalValues[nameof(Employee.HireDate)]!,
            (DateOnly?)card.OriginalValues[nameof(Employee.TerminationDate)]);
        List<Worked> after = [new(employee.HireDate, employee.TerminationDate)];
        after.AddRange(changes.Where(c => c.State == EntityState.Added).Select(c => c.Entity).OfType<PastEmployment>()
            .Select(p => new Worked(p.HireDate, p.TerminationDate)));

        // Ayın son günü ayrılan çalışılan günleri değiştirmez, ama çıkışı o aydadır; giriş ve son gün ayrıca karşılaştırılır.
        var changed = closed.FindAll(c => c.Days().Any(d =>
            before.Contains(d) != after.Exists(p => p.Contains(d))
            || (before.Start == d) != after.Exists(p => p.Start == d)
            || (before.End == d) != after.Exists(p => p.End == d)));

        // Kapanıştan sonra eklenen kişi o ayda zaten yoktur; tarihini düzeltmek donmuş ayı değiştirmez.
        var frozen = await FrozenInAsync(db, employee.Id, changed, cancellationToken);
        return changed.FindAll(c => frozen.Contains(c) || !c.Days().Any(before.Contains));
    }

    private static async Task<List<ClosedPeriod>> FrozenInAsync(
        TenantDbContext db, int employeeId, List<ClosedPeriod> closed, CancellationToken cancellationToken)
    {
        var ids = closed.ConvertAll(c => c.Id);
        var frozen = await db.Set<ClosedEmployee>().Where(p => p.EmployeeId == employeeId && ids.Contains(p.MonthClosingId))
            .Select(p => p.MonthClosingId).ToListAsync(cancellationToken);
        return closed.FindAll(c => frozen.Contains(c.Id));
    }

    private static ConflictException Closed(IEnumerable<ClosedPeriod> affected)
    {
        var months = affected.Select(c => c.Month).Distinct().Order().Select(m => m.ToString("MMMM yyyy", Turkish)).ToList();
        return new ConflictException(
            $"{string.Join(", ", months)} kapatılmış. Bu değişiklik {(months.Count == 1 ? "o ayı" : "o ayları")} da değiştireceği için kaydedilmedi. "
            + "Gerekiyorsa önce ayın kapanışı geri açılmalı.",
            ErrorCodes.MonthClosed);
    }

    private sealed record ClosedPeriod(int Id, DateOnly Month)
    {
        private DateOnly Last => Month.AddMonths(1).AddDays(-1);

        public bool Overlaps(DateOnly first, DateOnly last) => first <= Last && last >= Month;

        public IEnumerable<DateOnly> Days() => Enumerable.Range(0, Last.Day).Select(Month.AddDays);
    }

    /// <param name="EmployeeId">Boşsa firmanın kaydı.</param>
    /// <param name="From">Kaydın başladığı gün.</param>
    /// <param name="LaterStarts">Aynı sahibin bu türden bütün kayıtlarının başlangıçları.</param>
    private sealed record Term(int? EmployeeId, DateOnly From, IQueryable<DateOnly> LaterStarts);

    private sealed record Worked(DateOnly Start, DateOnly? End)
    {
        public bool Contains(DateOnly date) => date >= Start && (End is null || date <= End);
    }
}
