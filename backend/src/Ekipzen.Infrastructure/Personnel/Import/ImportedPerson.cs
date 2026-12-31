using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Infrastructure.Personnel.Import;

/// <summary>Kayıtlı kişi ve boş bilgileri tamamlanırken bakılan kayıtları.</summary>
/// <param name="Employee">Önceki dönemleriyle okunmuş satır.</param>
/// <param name="Wages">Bütün dönemlerinin ücretleri.</param>
/// <param name="Statuses">Bütün dönemlerinin sigorta ve vergi durumları.</param>
/// <param name="FrozenMonths">Kişinin donmuş olduğu kapalı aylar, eskiden yeniye.</param>
/// <param name="LastLeaveDay">İzin kaydı olan en geç gün.</param>
internal sealed record ImportedPerson(
    Employee Employee,
    IEnumerable<EmployeeWage> Wages,
    IEnumerable<EmployeePayrollStatus> Statuses,
    IEnumerable<DateOnly> FrozenMonths,
    DateOnly? LastLeaveDay)
{
    /// <summary>Kişinin süren ya da en son döneminde o günden sonra kapanmış ilk ay: o günden başlayan bir kayıt onu değiştirirdi.</summary>
    public DateOnly? FirstFrozenSince(DateOnly day) =>
        FrozenMonths.Where(month => month.AddMonths(1) > day).Select(month => (DateOnly?)month).FirstOrDefault();

    /// <summary>Süren ya da en son dönemin kayıtları, eskiden yeniye. Önceki dönemin kaydı bu dönemde geçerli değildir.</summary>
    public List<T> OfCurrentPeriod<T>(IEnumerable<T> terms)
        where T : IPayTerm
    {
        var periods = EmploymentPeriod.Of(Employee);
        var from = PayTerms.TermsFrom(periods, periods[^1]);
        return [.. terms.Where(term => term.EffectiveFrom >= from).OrderBy(term => term.EffectiveFrom)];
    }
}
