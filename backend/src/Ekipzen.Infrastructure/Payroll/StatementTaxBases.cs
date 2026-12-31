using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

/// <summary>Dökümdeki vergi matrahından ayın girdilerine ne yazılacağına karar verir. Kendisi yazmaz.</summary>
public sealed class StatementTaxBases(TenantDbContext db, EarlierPayrolls earlierPayrolls, EarlierTaxBaseReader reader)
{
    /// <remarks>Kaç kişi olursa olsun sorgu sayısı aynıdır.</remarks>
    /// <param name="closed">Dökümün ayı, kapanıştaki haliyle.</param>
    /// <param name="statements">Dökümü yazılan kişiler ve tutarları.</param>
    /// <param name="repeated">Dökümde birden çok satırı olanlar; yalnız ilk satırları yazıldı.</param>
    /// <param name="entries">Kişilerin bu aya yazılmış girdileri; yazılmamışsa yoktur.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <returns>Matrahı dökümden çıkan kişiler.</returns>
    public async Task<IReadOnlyDictionary<int, TaxBaseDecision>> DecideAsync(
        ClosedMonth closed, IReadOnlyDictionary<int, IReadOnlyDictionary<StatementLine, decimal>> statements,
        IReadOnlySet<int> repeated, IReadOnlyDictionary<int, MonthlyPayValues> entries, CancellationToken cancellationToken)
    {
        var month = closed.Month.First;
        var ids = statements.Keys.ToList();
        var employees = await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken);
        var statuses = (await db.Set<EmployeePayrollStatus>().AsNoTracking()
            .Where(s => ids.Contains(s.EmployeeId)).ToListAsync(cancellationToken)).ToLookup(s => s.EmployeeId);
        var earlier = await earlierPayrolls.ReadAsync(month, ids, [], cancellationToken);
        var employments = closed.Employments.ToLookup(e => e.EmployeeId);

        var decisions = new Dictionary<int, TaxBaseDecision>();
        foreach (var employee in employees)
        {
            var periods = EmploymentPeriod.Of(employee);
            var found = reader.Read(new EarlierTaxBaseSources
            {
                Month = month,
                External = statements[employee.Id],
                HasOtherRows = repeated.Contains(employee.Id),
                Periods = periods,
                AppliesMinimumWageExemption = employments[employee.Id].All(e => e.AppliesMinimumWageExemption is true),
                Statuses = [.. statuses[employee.Id]],
            });
            if (found is not null)
            {
                var entered = entries.GetValueOrDefault(employee.Id) ?? MonthlyPayValues.Empty;
                var history = new PayrollHistory(
                    periods, [.. earlier[employee.Id]], new Dictionary<DateOnly, MonthlyPayValues> { [month] = entered });
                decisions[employee.Id] = Decide(employee, found, entered, history.FindTaxBases(month, out _));
            }
        }

        return decisions;
    }

    private static TaxBaseDecision Decide(Employee employee, EarlierTaxBases found, MonthlyPayValues entered, BroughtForward? current)
    {
        if (current?.Source is TaxBaseSource.EarlierPayroll or TaxBaseSource.Entered)
        {
            return new TaxBaseDecision(entered, ExternalStatementTolerance.Matches(current.TaxBase, found.TaxBase)
                ? null
                : Report(current.Source == TaxBaseSource.Entered ? TaxBaseImport.DiffersFromEntered : TaxBaseImport.DiffersFromPayroll) with
                {
                    Current = current.TaxBase,
                });
        }

        // Dosyadan önceden dolan matrah yeni dosyanınkiyle değişir; yeni dosyadan güvenle bulunamıyorsa eskisi de kalmaz.
        return found switch
        {
            { IsEmpty: true } => new TaxBaseDecision(With(null, null), null),
            { Doubt: null } => new TaxBaseDecision(With(found.TaxBase, found.MinimumWageTaxBase), Report(TaxBaseImport.Filled)),
            _ => new TaxBaseDecision(
                With(null, null), Report(entered.HasTaxBases ? TaxBaseImport.Removed : TaxBaseImport.NeedsEntry) with { Doubt = found.Doubt }),
        };

        MonthlyPayValues With(decimal? taxBase, decimal? minimumWageTaxBase) => entered with
        {
            TaxBaseBefore = taxBase, MinimumWageTaxBaseBefore = minimumWageTaxBase, TaxBasesFromStatement = taxBase is not null,
        };

        ImportedTaxBase Report(TaxBaseImport result) => new(
            employee.Id, employee.FirstName, employee.LastName, result, found.TaxBase, found.MinimumWageTaxBase, found.Months, null, null);
    }
}

/// <param name="Entry">Ayın girdileri, dökümden sonra olması gereken haliyle.</param>
/// <param name="Report">Kişiye söylenecekler; bir şey yoksa boş.</param>
public sealed record TaxBaseDecision(MonthlyPayValues Entry, ImportedTaxBase? Report)
{
    public override string ToString() => nameof(TaxBaseDecision);
}
