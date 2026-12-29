using System.Security.Cryptography;
using System.Text;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

/// <summary>Onaylanmamış ayın bordrosu: kapanmış aydan ve bugünkü girdilerden her okumada yeniden hesaplanır.</summary>
public sealed class PayrollDrafts(
    TenantDbContext db, IClosedMonthReader closedMonths, EarlierPayrolls earlierPayrolls, PayrollRecordMapper mapper,
    PayslipCalculator calculator)
{
    /// <remarks>Kaç kişi olursa olsun sorgu sayısı aynıdır.</remarks>
    /// <param name="month">Ay.</param>
    /// <param name="employeeId">Yazılırsa yalnız bu kişi.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <returns>Ay kapalı değilse <c>null</c>.</returns>
    public async Task<PayrollDraft?> ReadAsync(TimesheetMonth month, int? employeeId, CancellationToken cancellationToken)
    {
        if (await closedMonths.FindAsync(month, cancellationToken) is not { } closed)
        {
            return null;
        }

        var employments = closed.Employments.Where(e => employeeId is null || e.EmployeeId == employeeId).ToLookup(e => e.EmployeeId);
        var ids = employments.Select(e => e.Key).ToList();
        var employees = await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .Where(e => ids.Contains(e.Id))
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
        var periods = employees.ToDictionary(e => e.Id, EmploymentPeriod.Of);
        var garnishments = (await db.Set<Garnishment>().AsNoTracking().Where(g => ids.Contains(g.EmployeeId))
            .ToListAsync(cancellationToken)).ToLookup(g => g.EmployeeId);
        var indebted = garnishments.Select(g => g.Key).ToList();
        var records = await ReadRecordsAsync(month.First, ids, indebted, cancellationToken);
        var earlier = await earlierPayrolls.ReadAsync(month.First, ids, indebted, cancellationToken);
        var settings = await db.FindSettingsAsync(month.First, cancellationToken);

        return new PayrollDraft(closed.ClosingId,
        [
            .. from employee in employees
               let entries = records[(employee.Id, MonthlyPayRecordKind.Entry)].ToDictionary(r => r.Month, mapper.ReadEntry)
               let history = new PayrollHistory(periods[employee.Id], [.. earlier[employee.Id]], entries)
               let external = mapper.ReadExternal(records[(employee.Id, MonthlyPayRecordKind.ExternalStatement)].SingleOrDefault())
               from employment in employments[employee.Id]
               select new PayrollDraftRow(employee.FirstName, employee.LastName, calculator.Calculate(new PayslipSources
               {
                   Employment = employment,
                   IsSplitMonth = employments[employee.Id].Count() > 1,
                   Settings = settings,
                   Entered = entries.GetValueOrDefault(month.First) ?? MonthlyPayValues.Empty,
                   History = history,
                   Garnishments = [.. garnishments[employee.Id]],
                   External = external,
               })),
        ]);
    }

    /// <summary>Ayın ve primin devredebileceği son iki ayın girdileri; icrası olanda bütün önceki aylarınki.</summary>
    private async Task<ILookup<(int, MonthlyPayRecordKind), MonthlyPayRecord>> ReadRecordsAsync(
        DateOnly month, List<int> ids, List<int> indebted, CancellationToken cancellationToken)
    {
        var carried = month.AddMonths(-PayrollHistory.PremiumCarryMonths);
        return (await db.Set<MonthlyPayRecord>().AsNoTracking()
            .Where(r => ids.Contains(r.EmployeeId)
                && (r.Month == month
                    || (r.Month < month && r.Kind == MonthlyPayRecordKind.Entry
                        && (r.Month >= carried || indebted.Contains(r.EmployeeId)))))
            .ToListAsync(cancellationToken)).ToLookup(r => (r.EmployeeId, r.Kind));
    }
}

public sealed record PayrollDraftRow(string FirstName, string LastName, Payslip Payslip)
{
    public override string ToString() => nameof(PayrollDraftRow);
}

/// <param name="ClosingId">Hesabın dayandığı kapanış.</param>
/// <param name="Rows">Ada göre; ayda iki dönemi olanın iki satırı vardır.</param>
public sealed record PayrollDraft(int ClosingId, IReadOnlyList<PayrollDraftRow> Rows)
{
    /// <summary>Hesaplanabilen kimse yoksa onaylanacak bir bordro da yoktur.</summary>
    public bool CanBeApproved => Rows.Any(r => r.Payslip.Statement is not null);

    /// <summary>Müşavirin gördüğünü işaretlemeden onaylayamayacağı kişiler var.</summary>
    public bool HasOpenItems => Rows.Any(r => r.Payslip.Comparison != ComparisonState.Matches || r.Payslip.HasOutdatedBases);

    /// <summary>Onayla donacak her şeyin özeti; aynı sayılarla yeniden kapanan ay da yeniden onay ister.</summary>
    public string Fingerprint()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(BitConverter.GetBytes(ClosingId));
        foreach (var row in Rows.OrderBy(r => r.Payslip.EmployeeId).ThenBy(r => r.Payslip.HiredOn))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(PayrollRecordMapper.Serialize(row.Payslip)));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    public override string ToString() => nameof(PayrollDraft);
}
