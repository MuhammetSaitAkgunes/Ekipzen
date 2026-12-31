using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Pay;
using Ekipzen.Infrastructure.Tenancy;

namespace Ekipzen.Infrastructure.Personnel.Import;

/// <summary>
/// Satırı bağlama işler, kaydetmez ve sorgu yapmaz. Yazılamayan bilgi satırın kalanını durdurmaz, nedeniyle söylenir;
/// önizleme de kayıt da buradan geçtiği için ikisi aynı şeyi söyler.
/// </summary>
public sealed class ImportWriter(
    TenantDbContext db, EmployeeCardMapper cards, PayrollStatusMapper statuses, WageMapper wages, ICurrentUser user, TimeProvider clock)
{
    private const string SimilarPerson =
        "Aynı ya da benzer adla kayıtlı biri var. Aynı kişiyse kaydetmeden önce kartındaki ad ve işe giriş tarihini dosyadakiyle aynı yapın, yoksa ikinci kart açılır.";

    private static readonly PayrollStatusValues NoStatus = new(null, null, null, null);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <param name="row">Firmada karşılığı bulunmayan satır.</param>
    /// <param name="nationalIdHash">Satırdaki TC'nin özeti.</param>
    /// <param name="hasSimilar">Aynı ya da benzer adla kayıtlı biri var.</param>
    internal (Employee Employee, ImportOutcome Outcome) Add(ImportEntry row, byte[]? nationalIdHash, bool hasSimilar)
    {
        var employee = new Employee
        {
            CreationRequestId = row.RequestId, CreatedAtUtc = Now, CreatedByUserId = user.RequiredUserId,
        };
        cards.Write(row.Card, nationalIdHash, employee);
        db.Add(employee);
        var person = new ImportedPerson(employee, [], [], [], null);
        List<ImportIssue> notices = hasSimilar ? [new(ImportField.FirstName, SimilarPerson)] : [];
        var status = CompleteStatus(row.Status ?? NoStatus, person, notices);
        var wage = CompleteWage(row.Wage, person, notices);
        return (employee, new ImportOutcome(ImportRowStatus.New)
        {
            Written = [.. CardCompletion.Written(row.Card), .. status.Filled], Wage = wage.Written, Notices = notices,
        });
    }

    /// <param name="row">Kim olduğu ve hangi dönemi anlattığı kesin olan satır.</param>
    /// <param name="nationalIdHash">Satırdaki TC'nin özeti.</param>
    /// <param name="person">Kayıtlı kişi.</param>
    /// <param name="registered">Yazılacak bir şey yoksa satırın sonucu.</param>
    internal ImportOutcome Complete(ImportEntry row, byte[]? nationalIdHash, ImportedPerson person, ImportOutcome registered)
    {
        var notices = new List<ImportIssue>();
        var card = CompleteCard(row.Card, nationalIdHash, person, notices);
        var status = CompleteStatus(row.Status ?? NoStatus, person, notices);
        var wage = CompleteWage(row.Wage, person, notices);
        IReadOnlyList<ImportField> written = [.. card.Filled, .. status.Filled];
        return registered with
        {
            Status = written.Count > 0 || wage.Written is not null ? ImportRowStatus.Completing : ImportRowStatus.Existing,
            Written = written,
            Differences = [.. card.Differences, .. status.Differences, .. wage.IsDifferent ? [ImportField.Wage] : Array.Empty<ImportField>()],
            Wage = wage.Written,
            Notices = notices,
        };
    }

    private Completion<EmployeeCard> CompleteCard(
        EmployeeCard file, byte[]? nationalIdHash, ImportedPerson person, List<ImportIssue> notices)
    {
        var employee = person.Employee;
        if (employee.TerminationDate is null && file.TerminationDate is { } left && LeavingProblem(person, left) is { } problem)
        {
            notices.Add(new ImportIssue(ImportField.TerminationDate, problem));
            file = file with { TerminationDate = null, TerminationReason = null };
        }

        var completion = CardCompletion.Of(cards.Read(employee), file);
        if (completion.Filled.Count > 0)
        {
            cards.Write(
                completion.Result, completion.Filled.Contains(ImportField.NationalId) ? nationalIdHash : employee.NationalIdHash, employee);
            employee.UpdatedAtUtc = Now;
            employee.UpdatedByUserId = user.RequiredUserId;
        }

        return completion;
    }

    private static string? LeavingProblem(ImportedPerson person, DateOnly left) =>
        person.FirstFrozenSince(left) is { } month
            ? $"{NameOf(month)} kapalı, ayrılış yazılmaz. Gerekiyorsa ayın kapanışını geri açıp yeniden aktarın."
            : person.LastLeaveDay > left
                ? "Bu tarihten sonraya izin kaydı var, ayrılış yazılmaz. Önce o izinleri iptal edin."
                : null;

    /// <summary>Dosya tarih söylemez: ilk kayıt işe girişten beri geçerli sayılır, sonra değişirse yeni ay eklenir.</summary>
    private Completion<PayrollStatusValues> CompleteStatus(PayrollStatusValues file, ImportedPerson person, List<ImportIssue> notices)
    {
        var known = person.OfCurrentPeriod(person.Statuses);
        var saved = known is [.., var last] ? statuses.Read(last) : NoStatus;
        if (saved is null)
        {
            return new(NoStatus, [], []);
        }

        var completion = CardCompletion.Of(saved, file);
        var from = known is [var first, ..] ? first.EffectiveFrom : Later(FirstStart(person.Employee), PayItemCatalog.FirstMonth);
        var problem = known.Count > 1
            ? "Kişinin birden çok tarihte sigorta ve vergi durumu kayıtlı; hangisinin tamamlanacağı belli değil, kartından yazın."
            : Frozen(person, from);
        if (completion.Filled.Count == 0 || problem is not null)
        {
            notices.AddRange(completion.Filled.Take(1).Select(field => new ImportIssue(field, problem!)));
            return completion with { Filled = [] };
        }

        statuses.Write(completion.Result, known is [var only] ? MarkUpdated(only) : AddStatus(person.Employee, from));
        return completion;
    }

    /// <summary>Ücret yalnız bu döneminde hiç ücreti olmayana yazılır; kayıtlı ücret ve sonraki zamlar değişmez.</summary>
    private (WrittenWage? Written, bool IsDifferent) CompleteWage(ImportWage? file, ImportedPerson person, List<ImportIssue> notices)
    {
        if (file is null)
        {
            return (null, false);
        }

        var known = person.OfCurrentPeriod(person.Wages);
        if (known.Count > 0)
        {
            var inForce = known.LastOrDefault(wage => wage.EffectiveFrom <= file.From) ?? known[0];
            return (null, file.Terms is not null && wages.Read(inForce) != file.Terms);
        }

        var from = Later(FirstStart(person.Employee), file.From);
        var problem = file.Terms is null ? file.Notice : WageProblem(person, from);
        if ((problem ?? file.Notice) is { } notice)
        {
            notices.Add(new ImportIssue(ImportField.Wage, notice));
        }

        if (problem is not null)
        {
            return (null, false);
        }

        db.Add(new EmployeeWage
        {
            EmployeeId = person.Employee.Id,
            Employee = person.Employee,
            EffectiveFrom = from,
            AmountProtected = wages.Protect(file.Terms!.Amount),
            Basis = file.Terms.Basis,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        });
        return (new WrittenWage(from, file.Terms), false);
    }

    private static string? WageProblem(ImportedPerson person, DateOnly from) =>
        person.Employee.TerminationDate < from ? "Kişi bu aydan önce ayrılmış." : Frozen(person, from);

    private static string? Frozen(ImportedPerson person, DateOnly from) => person.FirstFrozenSince(from) is { } month
        ? $"{NameOf(month)} kapalı ve değişmez, yazılmaz. Kapanışı geri açıp yeniden aktarın ya da sonraki aydan başlayarak kartından yazın."
        : null;

    private EmployeePayrollStatus AddStatus(Employee employee, DateOnly from)
    {
        var status = new EmployeePayrollStatus
        {
            EmployeeId = employee.Id, Employee = employee, EffectiveFrom = from, CreatedAtUtc = Now, CreatedByUserId = user.RequiredUserId,
        };
        db.Add(status);
        return status;
    }

    private EmployeePayrollStatus MarkUpdated(EmployeePayrollStatus status)
    {
        status.UpdatedAtUtc = Now;
        status.UpdatedByUserId = user.RequiredUserId;
        return status;
    }

    private static DateOnly FirstStart(Employee employee)
    {
        var periods = EmploymentPeriod.Of(employee);
        return PayTerms.FirstStart(periods, periods[^1]);
    }

    private static DateOnly Later(DateOnly one, DateOnly other) => one > other ? one : other;

    private static string NameOf(DateOnly month) => month.ToString("MMMM yyyy", TurkishText.Culture);
}
