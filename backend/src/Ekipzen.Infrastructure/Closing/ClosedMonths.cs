using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Closing;

/// <summary>Yürürlükteki kapanışlar ve donmuş kayıtları.</summary>
public sealed class ClosedMonths(TenantDbContext db, ClosedRecordMapper mapper) : IClosedMonthReader
{
    /// <returns>Ayın yürürlükteki kapanışı; ay açıksa <c>null</c>.</returns>
    public Task<MonthClosing?> FindClosingAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        var first = month.First;
        return db.Set<MonthClosing>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Month == first && c.ReopenedAtUtc == null, cancellationToken);
    }

    public async Task<ClosedMonth?> FindAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        if (await FindClosingAsync(month, cancellationToken) is not { } closing)
        {
            return null;
        }

        var people = await ReadPeopleAsync(closing, skip: 0, take: null, cancellationToken);
        return new ClosedMonth(closing.Id, month, closing.ClosedAtUtc, [.. people.SelectMany(p => p.Person.Employments)]);
    }

    /// <summary>Donmuş kişiler, bugünkü adlarına göre sıralı. Ad ayın parçası değildir, kartından gelir.</summary>
    /// <param name="closing">Kapanış.</param>
    /// <param name="skip">Atlanacak kişi.</param>
    /// <param name="take">Boşsa hepsi.</param>
    /// <param name="cancellationToken">İptal.</param>
    public async Task<List<ClosedPersonRow>> ReadPeopleAsync(
        MonthClosing closing, int skip, int? take, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(closing.Month);
        var rows =
            from frozen in db.Set<ClosedEmployee>().AsNoTracking()
            join employee in db.Set<Employee>() on frozen.EmployeeId equals employee.Id
            where frozen.MonthClosingId == closing.Id
            orderby employee.FirstName, employee.LastName, employee.Id
            select new { Frozen = frozen, employee.FirstName, employee.LastName };
        rows = rows.Skip(skip);
        var found = await (take is { } count ? rows.Take(count) : rows).ToListAsync(cancellationToken);
        return found.ConvertAll(r => new ClosedPersonRow(
            r.Frozen.EmployeeId, r.FirstName, r.LastName, mapper.Read(r.Frozen, month)));
    }

    public Task<int> CountPeopleAsync(int closingId, CancellationToken cancellationToken) =>
        db.Set<ClosedEmployee>().CountAsync(p => p.MonthClosingId == closingId, cancellationToken);

    /// <returns>Kişi o kapanışta yoksa <c>null</c>: kapanıştan sonra eklenmiştir ya da o ay çalışmamıştır.</returns>
    public async Task<ClosedPerson?> FindPersonAsync(MonthClosing closing, int employeeId, CancellationToken cancellationToken) =>
        await db.Set<ClosedEmployee>().AsNoTracking()
            .FirstOrDefaultAsync(p => p.MonthClosingId == closing.Id && p.EmployeeId == employeeId, cancellationToken) is { } row
            ? mapper.Read(row, TimesheetMonth.Of(closing.Month))
            : null;
}

public sealed record ClosedPersonRow(int EmployeeId, string FirstName, string LastName, ClosedPerson Person)
{
    public override string ToString() => nameof(ClosedPersonRow);
}
