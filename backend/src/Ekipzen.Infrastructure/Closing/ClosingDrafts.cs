using System.Security.Cryptography;
using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Pay;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Timesheets;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Closing;

/// <summary>Açık bir ayın, şimdi kapatılsaydı donacak hali ve kontrol listesi.</summary>
public sealed class ClosingDrafts(
    LiveMonths months, LivePay pay, IDocumentGapReader documents, EmployeeCardMapper cards, TimeProvider clock,
    ILogger<ClosingDrafts> logger)
{
    /// <remarks>Kaç kişi olursa olsun sorgu sayısı aynıdır.</remarks>
    public async Task<ClosingDraft> ReadAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        var live = await months.OfCompanyAsync(month, cancellationToken);
        var terms = await pay.ReadAsync(live, month, cancellationToken);
        var gaps = (await documents.ReadAsync(cancellationToken)).ToDictionary(g => g.Id, g => g.Missing.Count + g.Expired.Count);

        var people = live.Zip(terms, (person, periods) => Freeze(person, periods, month)).ToList();
        List<ClosingItemDto> items =
        [
            .. OfCompany(month, people.Count),
            .. people.SelectMany(p => p.Items(gaps.GetValueOrDefault(p.Row.EmployeeId))),
        ];
        return new ClosingDraft(people.ConvertAll(p => p.Row), [.. items.OrderByDescending(i => i.IsBlocker)]);
    }

    private IEnumerable<ClosingItemDto> OfCompany(TimesheetMonth month, int people)
    {
        if (month.Last >= clock.TodayInTurkey())
        {
            yield return new ClosingItem(Gap: ClosingGap.MonthNotFinished).ToDto(null);
        }

        if (people == 0)
        {
            yield return new ClosingItem(Gap: ClosingGap.NobodyWorked).ToDto(null);
        }
    }

    private DraftPerson Freeze(LiveMonth person, IReadOnlyList<PeriodTerms> periods, TimesheetMonth month)
    {
        var unreadable = new List<ClosingItem>();
        var frozen = new ClosedPerson(
            person.Result.Days, person.Result.Totals, person.Result.Issues,
            [.. periods.Select(p => Freeze(person.Employee, p, month, gap =>
                unreadable.Add(new ClosingItem(Gap: gap, Date: periods.Count > 1 ? p.Period.Start : null))))]);
        var card = person.Employee;
        return new DraftPerson(new ClosedPersonRow(card.Id, card.FirstName, card.LastName, frozen), unreadable);
    }

    private ClosedEmployment Freeze(Employee employee, PeriodTerms terms, TimesheetMonth month, Action<ClosingGap> reportUnreadable)
    {
        if (terms.IsWageUnreadable)
        {
            reportUnreadable(ClosingGap.WageUnreadable);
        }

        if (terms.IsStatusUnreadable)
        {
            reportUnreadable(ClosingGap.StatusUnreadable);
        }

        var job = employee.JobIn(terms.Period);
        var leftThisMonth = terms.Period.End is { } end && end <= month.Last;
        return new ClosedEmployment
        {
            EmployeeId = employee.Id,
            Month = month.First,
            HiredOn = terms.Period.Start,
            LeftOn = leftThisMonth ? terms.Period.End : null,
            TerminationReason = leftThisMonth ? ReadReason(employee.Id, job.ReasonProtected, reportUnreadable) : null,
            WorkType = job.WorkType,
            Days = terms.Month.Days,
            Totals = terms.Month.Totals,
            Wage = terms.Wage,
            Rates = [.. terms.Rates.All],
            ExtraPay = terms.ExtraPay.Lines,
            ExtraPayTotal = terms.ExtraPay.Total,
            PayNotices = terms.ExtraPay.Notices,
            Insurance = terms.Status?.Insurance,
            Incentive = terms.Status?.Incentive,
            Disability = terms.Status?.Disability,
            AppliesMinimumWageExemption = terms.Status?.AppliesMinimumWageExemption,
        };
    }

    private string? ReadReason(int employeeId, string? reasonProtected, Action<ClosingGap> reportUnreadable)
    {
        try
        {
            return cards.ReadReason(reasonProtected);
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{EmployeeId} numaralı personelin ayrılış nedeni açılamadı.", employeeId);
            reportUnreadable(ClosingGap.CardUnreadable);
            return null;
        }
    }

    private sealed record DraftPerson(ClosedPersonRow Row, List<ClosingItem> Unreadable)
    {
        public IEnumerable<ClosingItemDto> Items(int documentGaps)
        {
            var found = ClosingItem.Of(Row.Person, Unreadable).Select(i => i.ToDto(Row.ToDto()));
            return documentGaps == 0
                ? found
                : found.Append(new ClosingItem(Gap: ClosingGap.RequiredDocuments, Count: documentGaps).ToDto(Row.ToDto()));
        }
    }
}

/// <param name="People">Donacak kişiler, ada göre.</param>
/// <param name="Items">Kontrol listesi, engelleyenler önce.</param>
public sealed record ClosingDraft(IReadOnlyList<ClosedPersonRow> People, IReadOnlyList<ClosingItemDto> Items)
{
    public bool IsBlocked => Items.Any(i => i.IsBlocker);

    /// <summary>Donacak kayıtların metni, personel numarasına göre.</summary>
    public IReadOnlyList<(int EmployeeId, string Text)> Records { get; } =
        [.. People.OrderBy(p => p.EmployeeId).Select(p => (p.EmployeeId, ClosedRecordMapper.Serialize(p.Person)))];

    /// <summary>Donacak sayıların özeti: tek bir gün ya da tutar değişse değişir. Belge eksikleri ve adlar girmez.</summary>
    public string Fingerprint()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (_, text) in Records)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(text));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    public override string ToString() => nameof(ClosingDraft);
}

internal static class ClosingItems
{
    public static ClosingItemDto ToDto(this ClosingItem item, ClosingPersonDto? person) =>
        new(person, item.Issue, item.Notice, item.Gap, item.Date, item.Count, item.IsBlocker);

    public static ClosingPersonDto ToDto(this ClosedPersonRow row) => new(row.EmployeeId, row.FirstName, row.LastName);

    /// <summary>Dönemin karttaki çalışma şekli ve ayrılış nedeni; biten dönemin kartı ayrı satırdadır.</summary>
    public static (WorkType? WorkType, string? ReasonProtected) JobIn(this Employee employee, EmploymentPeriod period) =>
        employee.PastEmployments.FirstOrDefault(p => p.HireDate == period.Start) is { } past
            ? (past.WorkType, past.TerminationReasonProtected)
            : (employee.WorkType, employee.TerminationReasonProtected);
}
