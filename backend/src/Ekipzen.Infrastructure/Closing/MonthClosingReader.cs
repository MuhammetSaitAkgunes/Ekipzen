using System.Security.Cryptography;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Pay;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Infrastructure.Timesheets;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Closing;

public sealed class MonthClosingReader(
    TenantDbContext db, ClosingDrafts drafts, ClosedMonths closed, ClosedRecordMapper records, EmployeeCardMapper cards,
    TimeProvider clock) : IMonthClosingReader
{
    public async Task<IReadOnlyList<MonthStateDto>> OfYearAsync(int year, CancellationToken cancellationToken)
    {
        var (first, last) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        var closings = (await db.Set<MonthClosing>().AsNoTracking()
            .Where(c => c.Month >= first && c.Month <= last)
            .ToListAsync(cancellationToken)).ToLookup(c => c.Month.Month);
        return
        [
            .. Enumerable.Range(1, 12).Select(month =>
            {
                var inForce = closings[month].FirstOrDefault(c => c.IsInForce);
                return new MonthStateDto(
                    month, StateOf(new TimesheetMonth(year, month), [.. closings[month]]), inForce?.ClosedAtUtc, inForce?.ClosedByName);
            }),
        ];
    }

    public async Task<MonthClosingDto> OfMonthAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        var first = month.First;
        var history = await db.Set<MonthClosing>().AsNoTracking()
            .Where(c => c.Month == first).OrderByDescending(c => c.Id)
            .Select(c => new { Closing = c, People = c.People.Count })
            .ToListAsync(cancellationToken);
        var state = StateOf(month, [.. history.Select(h => h.Closing)]);
        List<ClosingRecordDto> records = history.ConvertAll(h => ToDto(h.Closing, h.People));
        if (history.Find(h => h.Closing.IsInForce) is { } inForce)
        {
            return await OfClosedAsync(inForce.Closing, records, cancellationToken);
        }

        var draft = await drafts.ReadAsync(month, cancellationToken);
        return new MonthClosingDto(
            state, draft.People.Count, draft.IsBlocked ? null : draft.Fingerprint(), draft.Items, MovementsOf(draft.People), [], records);
    }

    public async Task<IReadOnlyList<DateOnly>> LeftOutOfAsync(int employeeId, CancellationToken cancellationToken)
    {
        var periods = await db.ReadPeriodsAsync(employeeId, cancellationToken);
        var months = await db.Set<MonthClosing>()
            .Where(c => c.ReopenedAtUtc == null && !c.People.Any(p => p.EmployeeId == employeeId))
            .OrderBy(c => c.Month).Select(c => c.Month).ToListAsync(cancellationToken);
        return months.FindAll(m => periods.Any(p => p.Overlaps(m, TimesheetMonth.Of(m).Last)));
    }

    private async Task<MonthClosingDto> OfClosedAsync(
        MonthClosing closing, IReadOnlyList<ClosingRecordDto> history, CancellationToken cancellationToken)
    {
        var people = await closed.ReadPeopleAsync(closing, skip: 0, take: null, cancellationToken);
        return new MonthClosingDto(
            MonthState.Closed, people.Count, Fingerprint: null,
            [.. people.SelectMany(p => ClosingItem.Of(p.Person, []).Select(i => i.ToDto(p.ToDto()))).OrderByDescending(i => i.IsBlocker)],
            MovementsOf(people), await FindLaterChangesAsync(closing, people, cancellationToken), history);
    }

    private static List<MovementDto> MovementsOf(IEnumerable<ClosedPersonRow> people) =>
    [
        .. from person in people
           from employment in person.Person.Employments
           let hiredOn = employment.HiredOn >= employment.Month ? employment.HiredOn : (DateOnly?)null
           where hiredOn is not null || employment.LeftOn is not null
           select new MovementDto(person.ToDto(), hiredOn, employment.LeftOn),
    ];

    /// <summary>Kartın, kapalı ayda da değiştirilebilen alanları; değişen kişi ay açılırsa farklı hesaplanabilir.</summary>
    private async Task<List<LaterChangeDto>> FindLaterChangesAsync(
        MonthClosing closing, List<ClosedPersonRow> people, CancellationToken cancellationToken)
    {
        var frozen = people.ToDictionary(p => p.EmployeeId, p => p.Person);
        var working = await db.Set<Employee>().AsNoTracking().WorkingIn(TimesheetMonth.Of(closing.Month))
            .Include(e => e.PastEmployments)
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
        return
        [
            .. from employee in working
               from change in ChangesOf(employee, frozen.GetValueOrDefault(employee.Id))
               select new LaterChangeDto(new ClosingPersonDto(employee.Id, employee.FirstName, employee.LastName), change),
        ];
    }

    private IEnumerable<LaterChange> ChangesOf(Employee employee, ClosedPerson? frozen)
    {
        if (frozen is null)
        {
            return [LaterChange.EmployeeAdded];
        }

        var periods = EmploymentPeriod.Of(employee);
        return frozen.Employments.SelectMany(employment =>
        {
            // Giriş açık bir aya kaydırılmış olabilir; kapalı ayda çalışılan günler değişmediği için dönem onlardan bulunur.
            var firstDay = employment.HiredOn > employment.Month ? employment.HiredOn : employment.Month;
            var period = periods.FirstOrDefault(p => p.Contains(firstDay));
            return period is null ? [LaterChange.HireDateChanged] : ChangesOf(employment, period, employee.JobIn(period));
        }).Distinct();
    }

    private IEnumerable<LaterChange> ChangesOf(
        ClosedEmployment frozen, EmploymentPeriod period, (WorkType? WorkType, string? ReasonProtected) job)
    {
        if (frozen.HiredOn != period.Start)
        {
            yield return LaterChange.HireDateChanged;
        }

        if (frozen.WorkType != job.WorkType)
        {
            yield return LaterChange.WorkTypeChanged;
        }

        if (frozen.LeftOn is not null && IsReasonChanged(frozen, job.ReasonProtected))
        {
            yield return LaterChange.TerminationReasonChanged;
        }
    }

    /// <summary>Açılamayan nedenin değişip değişmediği bilinmez; onu kişinin sayfası söyler.</summary>
    private bool IsReasonChanged(ClosedEmployment frozen, string? reasonProtected)
    {
        try
        {
            return cards.ReadReason(reasonProtected) != frozen.TerminationReason;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private MonthState StateOf(TimesheetMonth month, List<MonthClosing> closings) => closings switch
    {
        _ when closings.Exists(c => c.IsInForce) => MonthState.Closed,
        _ when month.Last >= clock.TodayInTurkey() => MonthState.NotFinished,
        { Count: > 0 } => MonthState.Reopened,
        _ => MonthState.Open,
    };

    private ClosingRecordDto ToDto(MonthClosing closing, int people) => new(
        closing.Id, closing.ClosedAtUtc, closing.ClosedByName, people,
        closing.IsInForce
            ? null
            : new ReopeningDto(
                closing.ReopenedAtUtc!.Value, closing.ReopenedByName!, closing.ReopenedByRole!.Value, records.ReadReason(closing)!));
}
