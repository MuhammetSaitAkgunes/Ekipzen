using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

/// <summary>Bir aydan önceki yürürlükteki onaylı bordrolar ve onaylı bir ayın onlara hâlâ uyup uymadığı.</summary>
public sealed class EarlierPayrolls(TenantDbContext db, PayrollRecordMapper mapper)
{
    /// <summary>
    /// Yılın bütün ayları, prim tavanının devredebileceği son iki ay ve icrası olanda bütün geçmiş. Matrah zincirinin ileriki
    /// halkaları da denetlendiği için yalnız son ay yetmez.
    /// </summary>
    public async Task<ILookup<int, EarlierPayslip>> ReadAsync(
        DateOnly month, IReadOnlyCollection<int> employeeIds, IReadOnlyCollection<int> indebted, CancellationToken cancellationToken)
    {
        var (year, carried) = (new DateOnly(month.Year, 1, 1), month.AddMonths(-PayrollHistory.PremiumCarryMonths));
        var rows = await db.Set<ApprovedPayslip>().AsNoTracking().InForce()
            .Where(p => employeeIds.Contains(p.EmployeeId) && p.Payroll!.Month < month
                && (p.Payroll.Month >= year || p.Payroll.Month >= carried || indebted.Contains(p.EmployeeId)))
            .Select(p => new { Row = p, p.Payroll!.Month })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(r => r.Row.EmployeeId, r => new EarlierPayslip(r.Row.ApprovedPayrollId, mapper.Read(r.Row, r.Month)));
    }

    /// <summary>Ayın ve primin devredebileceği son iki ayın girdileri; icrası olanda bütün önceki aylarınki.</summary>
    public async Task<ILookup<(int, MonthlyPayRecordKind), MonthlyPayRecord>> ReadRecordsAsync(
        DateOnly month, IReadOnlyCollection<int> employeeIds, IReadOnlyCollection<int> indebted, CancellationToken cancellationToken)
    {
        var carried = month.AddMonths(-PayrollHistory.PremiumCarryMonths);
        return (await db.Set<MonthlyPayRecord>().AsNoTracking()
            .Where(r => employeeIds.Contains(r.EmployeeId)
                && (r.Month == month
                    || (r.Month < month && r.Kind == MonthlyPayRecordKind.Entry
                        && (r.Month >= carried || indebted.Contains(r.EmployeeId)))))
            .ToListAsync(cancellationToken)).ToLookup(r => (r.EmployeeId, r.Kind));
    }

    /// <summary>
    /// Donmuş bordronun önceki aylardan aldıklarını o ayların bugünkü haliyle karşılaştırır; uyarı bugüne göre yazılır, donmuş
    /// tutarlar değişmez.
    /// </summary>
    public async Task<List<PayrollDraftRow>> CheckBasesAsync(
        DateOnly month, List<PayrollDraftRow> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(r => r.Payslip.EmployeeId).Distinct().ToList();
        var indebted = rows.Where(r => r.Payslip.Input is { Garnishments.Count: > 0 }).Select(r => r.Payslip.EmployeeId).Distinct().ToList();
        var periods = (await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken)).ToDictionary(e => e.Id, EmploymentPeriod.Of);
        var earlier = await ReadAsync(month, ids, indebted, cancellationToken);
        var records = await ReadRecordsAsync(month, ids, indebted, cancellationToken);
        return rows.ConvertAll(row =>
        {
            var id = row.Payslip.EmployeeId;
            var entries = records[(id, MonthlyPayRecordKind.Entry)].ToDictionary(r => r.Month, mapper.ReadEntry);
            return row with { Payslip = row.Payslip.WithNoticesOf(new PayrollHistory(periods[id], [.. earlier[id]], entries)) };
        });
    }
}
