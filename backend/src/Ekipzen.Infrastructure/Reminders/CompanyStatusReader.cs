using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Expiry;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Reminders;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Payroll;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Reminders;

/// <remarks>Personel ve ay sayısından bağımsız sayıda sorgu; panel bunu her firma için bir kez çalıştırır.</remarks>
public sealed class CompanyStatusReader(
    TenantDbContext db, IDocumentGapReader gaps, IExpiringDocuments expiring, PayrollCalculator calculator, LastReminders reminders,
    TimeProvider clock) : ICompanyStatusReader
{
    public async Task<CompanyStatus> ReadAsync(CancellationToken cancellationToken) => new(
        await ReadPendingAsync(clock.TodayInTurkey(), cancellationToken),
        (await reminders.ReadAsync(cancellationToken)).Latest);

    public async Task<PendingWork> ReadPendingAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var lastFinished = TimesheetMonth.Of(TimesheetMonth.Of(today).First.AddDays(-1));
        var closings = await db.Set<MonthClosing>().AsNoTracking()
            .Select(c => new { c.Month, c.ClosedAtUtc, IsInForce = c.ReopenedAtUtc == null }).ToListAsync(cancellationToken);
        var closed = closings.Where(c => c.IsInForce).Select(c => c.Month).ToHashSet();
        var payrolls = await FindPayrollsAsync(lastFinished, closed, cancellationToken);
        var approvable = payrolls.Where(p => p.CanBeCalculated).Select(p => p.Month).ToHashSet();
        return new PendingWork(
            await FindOpenMonthsAsync(lastFinished, closings.ConvertAll(c => c.Month), closed, cancellationToken),
            await FindExpiredAsync(today, cancellationToken),
            await FindMissingAsync(cancellationToken),
            payrolls)
        {
            LastClosingUtc = closings.Where(c => c.IsInForce && approvable.Contains(c.Month)).Max(c => (DateTime?)c.ClosedAtUtc),
        };
    }

    /// <summary>Kimsenin çalışmadığı ay kapatılamaz, bu yüzden beklenmez.</summary>
    private async Task<IReadOnlyList<AwaitedMonth>> FindOpenMonthsAsync(
        TimesheetMonth lastFinished, List<DateOnly> everClosed, HashSet<DateOnly> closed, CancellationToken cancellationToken)
    {
        var periods = await db.Set<Employee>().Select(e => new { e.HireDate, e.TerminationDate })
            .Concat(db.Set<PastEmployment>().Select(p => new { p.HireDate, TerminationDate = (DateOnly?)p.TerminationDate }))
            .Distinct().ToListAsync(cancellationToken);

        bool Worked(TimesheetMonth month) => periods.Exists(p =>
            p.HireDate <= month.Last && (p.TerminationDate is null || p.TerminationDate >= month.First));

        var months = AwaitedMonths.Find(
            lastFinished, EarliestOf(everClosed),
            month => TimesheetPeriod.Covers(month.First) && !closed.Contains(month.First) && Worked(month));
        return [.. months.Select(month => new AwaitedMonth(month, IsReopened: everClosed.Contains(month)))];
    }

    /// <summary>Daha eski ayın kanuni tutarı kayıtlı değildir, bordrosu hiçbir zaman onaylanamaz.</summary>
    private static readonly DateOnly FirstPayrollMonth = StatutoryCalendar.Official.Periods.Min(p => p.From);

    /// <summary>Kapanmış her ay onay bekler; hiç bordro onaylanmamış olsa da.</summary>
    private async Task<IReadOnlyList<AwaitedPayroll>> FindPayrollsAsync(
        TimesheetMonth lastFinished, HashSet<DateOnly> closed, CancellationToken cancellationToken)
    {
        var approved = await db.Set<ApprovedPayroll>().InForce().Select(p => p.Month).ToListAsync(cancellationToken);
        var months = AwaitedMonths.Find(
            lastFinished, EarliestOf(closed),
            month => month.First >= FirstPayrollMonth && closed.Contains(month.First) && !approved.Contains(month.First));
        return [.. months.Select(month => new AwaitedPayroll(month, CanBeCalculated: calculator.RefuseMonth(month) is null))];
    }

    private async Task<IReadOnlyList<PendingDocument>> FindExpiredAsync(DateOnly today, CancellationToken cancellationToken) =>
    [
        .. (await expiring.ListAsync(today.AddDays(-1), cancellationToken))
            .OrderBy(d => d.ExpiresOn).ThenBy(d => d.EmployeeId).ThenBy(d => d.DocumentId)
            .Select(d => new PendingDocument(d.EmployeeId, d.EmployeeName, d.TypeCode, d.ExpiresOn)),
    ];

    private async Task<IReadOnlyList<PendingDocument>> FindMissingAsync(CancellationToken cancellationToken) =>
    [
        .. from person in await gaps.ReadAsync(cancellationToken)
           from type in person.Missing
           select new PendingDocument(person.Id, $"{person.FirstName} {person.LastName}", type),
    ];

    private static DateOnly? EarliestOf(IReadOnlyCollection<DateOnly> months) => months.Count == 0 ? null : months.Min();
}
