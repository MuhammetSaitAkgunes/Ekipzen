using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

public sealed class PayrollReader(
    TenantDbContext db, PayrollDrafts drafts, PayrollRecordMapper mapper, PayrollCalculator calculator) : IPayrollReader
{
    public async Task<PayrollMonthDto> OfMonthAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        var first = month.First;
        var history = await db.Set<ApprovedPayroll>().AsNoTracking().Include(p => p.Closing)
            .Where(p => p.Month == first).OrderByDescending(p => p.Id).ToListAsync(cancellationToken);
        var approvals = history.ConvertAll(ToDto);
        var settings = (await db.FindSettingsAsync(first, cancellationToken))?.ToDto();
        var unsupported = calculator.RefuseMonth(first)?.Message;
        if (approvals.Find(a => a.IsInForce) is { } inForce)
        {
            var frozen = await ReadFrozenAsync(inForce.Id, first, employeeId: null, cancellationToken);
            return new PayrollMonthDto(
                PayrollState.Approved, unsupported, settings, Fingerprint: null, frozen.Exists(r => r.Payslip.Comparison != ComparisonState.Matches),
                await HasLostBasisAsync(frozen, cancellationToken), ToItems(frozen), approvals);
        }

        return await drafts.ReadAsync(month, employeeId: null, cancellationToken) is { } draft
            ? new PayrollMonthDto(
                PayrollState.Draft, unsupported, settings, draft.CanBeApproved ? draft.Fingerprint() : null, draft.HasOpenItems,
                HasLostBasis: false, ToItems(draft.Rows), approvals)
            : new PayrollMonthDto(PayrollState.MonthOpen, unsupported, settings, null, false, false, [], approvals);
    }

    public async Task<PayrollPersonDetailDto> OfEmployeeAsync(
        TimesheetMonth month, int employeeId, CancellationToken cancellationToken)
    {
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        var first = month.First;
        var name = await db.Set<Employee>().Where(e => e.Id == employeeId).Select(e => new { e.FirstName, e.LastName })
            .SingleAsync(cancellationToken);
        var (state, rows) = await ReadPayslipsAsync(month, employeeId, cancellationToken);
        var records = await db.Set<MonthlyPayRecord>().AsNoTracking()
            .Where(r => r.EmployeeId == employeeId && r.Month == first).ToListAsync(cancellationToken);
        var entry = records.Find(r => r.Kind == MonthlyPayRecordKind.Entry);
        var external = records.Find(r => r.Kind == MonthlyPayRecordKind.ExternalStatement);
        var debts = (await db.Set<Garnishment>().AsNoTracking()
                .Where(g => g.EmployeeId == employeeId && g.ServedOn < first).OrderBy(g => g.SortOrder).ToListAsync(cancellationToken))
            .Where(g => PayslipCalculator.Concerns(g, first) && PayslipCalculator.NeedsPaidDebt(g));
        return new PayrollPersonDetailDto(
            employeeId, name.FirstName, name.LastName, state, [.. rows.Select(r => r.Payslip.ToDto())],
            new EntryDto(entry?.Version, mapper.ReadEntry(entry)),
            new ExternalStatementDto(
                external?.Version, [.. mapper.ReadExternal(external).Select(a => new ExternalAmount(a.Key, a.Value))]),
            [.. debts.Select(g => new GarnishmentDebtDto(g.Id, g.Office, g.FileNumber))]);
    }

    private async Task<(PayrollState State, IReadOnlyList<PayrollDraftRow> Rows)> ReadPayslipsAsync(
        TimesheetMonth month, int employeeId, CancellationToken cancellationToken)
    {
        var first = month.First;
        var approved = await db.Set<ApprovedPayroll>().InForce().Where(p => p.Month == first).Select(p => (int?)p.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (approved is { } payrollId)
        {
            return (PayrollState.Approved, await ReadFrozenAsync(payrollId, first, employeeId, cancellationToken));
        }

        return await drafts.ReadAsync(month, employeeId, cancellationToken) is { } draft
            ? (PayrollState.Draft, draft.Rows)
            : (PayrollState.MonthOpen, []);
    }

    /// <summary>Donmuş bordro, bugünkü adlarla. Ad bordronun parçası değildir, karttan gelir.</summary>
    private async Task<List<PayrollDraftRow>> ReadFrozenAsync(
        int payrollId, DateOnly month, int? employeeId, CancellationToken cancellationToken)
    {
        var rows = await (
            from payslip in db.Set<ApprovedPayslip>().AsNoTracking()
            join employee in db.Set<Employee>() on payslip.EmployeeId equals employee.Id
            where payslip.ApprovedPayrollId == payrollId && (employeeId == null || payslip.EmployeeId == employeeId)
            orderby employee.FirstName, employee.LastName, employee.Id, payslip.HiredOn
            select new { Payslip = payslip, employee.FirstName, employee.LastName }).ToListAsync(cancellationToken);
        return rows.ConvertAll(r => new PayrollDraftRow(r.FirstName, r.LastName, mapper.Read(r.Payslip, month)));
    }

    /// <summary>Matrahın alındığı önceki bordro sonradan düştüyse bu ayın vergisi de değişebilir.</summary>
    private async Task<bool> HasLostBasisAsync(List<PayrollDraftRow> rows, CancellationToken cancellationToken)
    {
        var used = rows.Select(r => r.Payslip.TaxBasesPayrollId).OfType<int>().Distinct().ToList();
        return used.Count > 0
            && await db.Set<ApprovedPayroll>().InForce().CountAsync(p => used.Contains(p.Id), cancellationToken) < used.Count;
    }

    private static List<PayrollPersonDto> ToItems(IEnumerable<PayrollDraftRow> rows) =>
        [.. rows.Select(r => r.Payslip.ToListItem(r.FirstName, r.LastName))];

    private PayrollApprovalDto ToDto(ApprovedPayroll payroll) => new(
        payroll.Id, Utc(payroll.ApprovedAtUtc), payroll.ApprovedByName,
        IsInForce: payroll.WithdrawnAtUtc is null && payroll.Closing!.ReopenedAtUtc is null,
        payroll.WithdrawnAtUtc is { } withdrawnAt
            ? new WithdrawalDto(Utc(withdrawnAt), payroll.WithdrawnByName!, mapper.ReadReason(payroll))
            : null);

    private static DateTime Utc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);
}
