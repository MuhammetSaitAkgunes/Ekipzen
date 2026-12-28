using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Infrastructure.Leave;

namespace Ekipzen.Infrastructure.Timesheets;

/// <summary>Açık ayı her okumada yeniden hesaplar, kapalı ayı donmuş kayıttan okur.</summary>
public sealed class TimesheetReader(LiveMonths live, ClosedMonths closed, LeaveMapper leaveMapper) : ITimesheetReader
{
    public async Task<CompanyTimesheetDto> OfCompanyAsync(GetCompanyTimesheetQuery query, CancellationToken cancellationToken)
    {
        var month = new TimesheetMonth(query.Year, query.Month);
        var closing = await closed.FindClosingAsync(month, cancellationToken);
        var (unclear, people) = closing is null
            ? await ReadLiveAsync(query, month, cancellationToken)
            : (0, await ReadClosedAsync(query, closing, cancellationToken));
        return new CompanyTimesheetDto(
            month.Year, month.Month,
            [.. HolidayCalendar.OfYear(month.Year).Where(h => h.Date.Month == month.Month)],
            unclear, people, ToDto(closing));
    }

    public async Task<EmployeeTimesheetDto> OfEmployeeAsync(
        int employeeId, TimesheetMonth month, CancellationToken cancellationToken)
    {
        var person = await live.OfEmployeeAsync(employeeId, month, cancellationToken)
            ?? throw new NotFoundException("Personel bulunamadı.");
        var leaveDays = new LeaveDays(person.Schedule);
        var shown = new EmployeeTimesheetDto(
            employeeId, person.Employee.FirstName, person.Employee.LastName,
            ToDtos(person.Result.Days), person.Result.Totals, ToDtos(person.Result.Issues), person.Entries,
            person.Leaves.ConvertAll(l => leaveMapper.ToDto(l, leaveDays)));
        if (await closed.FindClosingAsync(month, cancellationToken) is not { } closing)
        {
            return shown;
        }

        // Kapalı ayın kayıtları ve izinleri değişemez, canlı listeleri gösterilebilir; sayılar yalnız donmuş kayıttan gelir.
        return await closed.FindPersonAsync(closing, employeeId, cancellationToken) is { } frozen
            ? shown with
            {
                Closing = ToDto(closing), Days = ToDtos(frozen.Days), Totals = frozen.Totals, Issues = ToDtos(frozen.Issues),
            }
            : LeftOut(shown, person, month) with { Closing = ToDto(closing) };
    }

    /// <summary>Kişi donmuş ayda yok: günleri boştur. Kartına göre o ay çalışıyorsa bu ayrıca söylenir.</summary>
    private static EmployeeTimesheetDto LeftOut(EmployeeTimesheetDto shown, LiveMonth person, TimesheetMonth month)
    {
        var empty = EmployeeMonth.Calculate(month, new MonthSources([], person.Schedule, [], []));
        return shown with
        {
            Days = ToDtos(empty.Days), Totals = empty.Totals, Issues = [], IsLeftOut = person.Result.Periods.Count > 0,
        };
    }

    /// <remarks>Belirsiz kalanlar ancak hesaplanınca bilindiği için sayfa, bütün firma hesaplandıktan sonra kesilir.</remarks>
    private async Task<(int Unclear, PagedResult<TimesheetRowDto> People)> ReadLiveAsync(
        GetCompanyTimesheetQuery query, TimesheetMonth month, CancellationToken cancellationToken)
    {
        var people = await live.OfCompanyAsync(month, cancellationToken);
        var unclear = people.FindAll(p => p.Result.Issues.Any(i => i.IsUnclear));
        var listed = query.OnlyUnclear ? unclear : people;
        return (unclear.Count, new PagedResult<TimesheetRowDto>(
            [.. listed.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(p => new TimesheetRowDto(
                p.Employee.Id, p.Employee.FirstName, p.Employee.LastName,
                ToDtos(p.Result.Days), p.Result.Totals, ToDtos(p.Result.Issues)))],
            listed.Count, query.Page, query.PageSize));
    }

    /// <summary>Belirsiz kalanı olan ay kapatılamaz; süzgeç açıksa liste boştur.</summary>
    private async Task<PagedResult<TimesheetRowDto>> ReadClosedAsync(
        GetCompanyTimesheetQuery query, MonthClosing closing, CancellationToken cancellationToken)
    {
        if (query.OnlyUnclear)
        {
            return new PagedResult<TimesheetRowDto>([], 0, query.Page, query.PageSize);
        }

        var people = await closed.ReadPeopleAsync(closing, (query.Page - 1) * query.PageSize, query.PageSize, cancellationToken);
        return new PagedResult<TimesheetRowDto>(
            people.ConvertAll(p => new TimesheetRowDto(
                p.EmployeeId, p.FirstName, p.LastName, ToDtos(p.Person.Days), p.Person.Totals, ToDtos(p.Person.Issues))),
            await closed.CountPeopleAsync(closing.Id, cancellationToken), query.Page, query.PageSize);
    }

    private static List<TimesheetDayDto> ToDtos(IEnumerable<TimesheetDay> days) =>
        [.. days.Select(d => new TimesheetDayDto(d.Date, d.Kind, d.Holiday?.Name, d.Leave?.Code, d.Reason?.Name, d.WorkedMinutes))];

    private static List<TimesheetIssueDto> ToDtos(IEnumerable<TimesheetIssue> issues) =>
        [.. issues.Select(i => new TimesheetIssueDto(i.Kind, i.IsUnclear, i.Date, i.EntryId))];

    private static TimesheetClosingDto? ToDto(MonthClosing? closing) =>
        closing is null ? null : new TimesheetClosingDto(closing.ClosedAtUtc, closing.ClosedByName);
}
