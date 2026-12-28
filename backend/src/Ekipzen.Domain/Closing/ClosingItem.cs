using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Domain.Closing;

/// <summary>Kapanışta puantajın (<see cref="TimesheetIssueKind"/>) ve hesabın (<see cref="PayNotice"/>) söylemediği eksikler.</summary>
public enum ClosingGap
{
    /// <summary>Ay daha bitmedi.</summary>
    MonthNotFinished,

    /// <summary>O ay çalışan kimse yok, donacak bir sayı da yok.</summary>
    NobodyWorked,

    WageUnreadable,

    StatusUnreadable,

    /// <summary>Karttaki ayrılış nedeni açılamıyor.</summary>
    CardUnreadable,

    WageMissing,

    InsuranceMissing,

    /// <summary>Ay içinde ayrılmış, nedeni yazılmamış; SGK çıkış bildirimi onu ister.</summary>
    TerminationReasonMissing,

    /// <summary>Zorunlu belgesi eksik ya da süresi dolmuş.</summary>
    RequiredDocuments,
}

/// <summary>Kontrol listesinin bir satırı. İlk üç alandan yalnız biri doludur.</summary>
/// <param name="Issue">Puantajda belirsiz kalan ya da uyarı.</param>
/// <param name="Notice">Ek kazanç hesabının uyarısı.</param>
/// <param name="Gap">Kapanışın kendi denetimi.</param>
/// <param name="Date">Hangi gün ya da ay içinde iki dönemi olan kişide hangi dönem.</param>
/// <param name="Count">Kaç belge.</param>
public sealed record ClosingItem(
    TimesheetIssueKind? Issue = null, PayNotice? Notice = null, ClosingGap? Gap = null, DateOnly? Date = null, int? Count = null)
{
    /// <summary>
    /// Bu dururken ay kapatılamaz: kişinin ayı hesaplanamıyordur ve donan sayı yanlış olurdu. Girilmemiş ücret ya da sigorta
    /// durumu engellemez, donmuş kayda boş yazılır; bordro o kişiyi hesaplamayı reddeder.
    /// </summary>
    public bool IsBlocker => Issue is { } issue
        ? new TimesheetIssue(issue).IsUnclear
        : Gap is ClosingGap.MonthNotFinished or ClosingGap.NobodyWorked or ClosingGap.WageUnreadable
            or ClosingGap.StatusUnreadable or ClosingGap.CardUnreadable;

    /// <summary>Bir kişinin donacak ya da donmuş ayından çıkan satırlar, engelleyenler önce.</summary>
    /// <param name="person">Kişinin ayı.</param>
    /// <param name="unreadable">Kayıtlı ama açılamayanlar. Donmuş ayda olmaz, kapanışı engellerler.</param>
    public static IReadOnlyList<ClosingItem> Of(ClosedPerson person, IReadOnlyCollection<ClosingItem> unreadable)
    {
        var isRehired = person.Employments.Count > 1;
        return
        [
            .. unreadable
                .Concat(person.Issues.Select(i => new ClosingItem(Issue: i.Kind, Date: i.Date)))
                .Concat(person.Employments.SelectMany(e => OfEmployment(e, isRehired ? e.HiredOn : null, unreadable)))
                .OrderByDescending(i => i.IsBlocker),
        ];
    }

    private static IEnumerable<ClosingItem> OfEmployment(
        ClosedEmployment employment, DateOnly? period, IReadOnlyCollection<ClosingItem> unreadable)
    {
        (ClosingGap Gap, bool Applies)[] gaps =
        [
            (ClosingGap.WageMissing, employment.Wage is null && !Has(ClosingGap.WageUnreadable)),
            (ClosingGap.InsuranceMissing, employment.Insurance is null && !Has(ClosingGap.StatusUnreadable)),
            (ClosingGap.TerminationReasonMissing,
                employment.LeftOn is not null && employment.TerminationReason is null && !Has(ClosingGap.CardUnreadable)),
        ];
        return gaps.Where(g => g.Applies).Select(g => new ClosingItem(Gap: g.Gap, Date: period))
            .Concat(employment.PayNotices
                .Where(n => n is not (PayNotice.WageMissing or PayNotice.WageUnreadable))
                .Select(n => new ClosingItem(Notice: n, Date: period)));

        bool Has(ClosingGap gap) => unreadable.Any(u => u.Gap == gap && u.Date == period);
    }
}
