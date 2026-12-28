using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ekipzen.Infrastructure.Pay;

public sealed class PayRuleStore(TenantDbContext db, ICurrentUser user, TimeProvider clock) : IPayRuleStore
{
    public async Task<PayRulesDto> ReadAsync(int? employeeId, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(clock.TodayInTurkey()).First;
        IReadOnlyList<EmploymentPeriod> periods = employeeId is { } id ? await db.ReadPeriodsAsync(id, cancellationToken) : [];
        var rules = await db.Set<PayRule>().AsNoTracking()
            .Where(r => r.EmployeeId == null || r.EmployeeId == employeeId)
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var listed = rules.FindAll(r => r.EmployeeId == employeeId);
        var period = periods.Count == 0 ? null : PayTerms.Current(periods, month);
        var current = period is null ? listed.InForce(month) : listed.InForce(periods, period, month);
        return new PayRulesDto(
            (period is null
                ? PayRates.OfCompany(rules, month)
                : PayRates.OfEmployee(rules, employeeId!.Value, periods, period, month)).All,
            listed.ConvertAll(r => new PayRuleDto(r.EffectiveFrom, r.Version, r == current, ValuesOf(r))),
            periods.Rehires());
    }

    public async Task SaveAsync(
        int? employeeId, DateOnly effectiveFrom, byte[]? version, IReadOnlyList<PayRuleValue> values,
        CancellationToken cancellationToken)
    {
        await using var transaction = await LockOwnerAsync(employeeId, cancellationToken);
        IReadOnlyList<EmploymentPeriod> periods = employeeId is { } id ? await db.ReadPeriodsAsync(id, cancellationToken) : [];
        await db.SaveTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken),
            version,
            isWritten: rule => HasValues(rule, values),
            write: rule =>
            {
                if (rule is null)
                {
                    periods.EnsureStartsPeriod(effectiveFrom);
                }

                Write(rule, employeeId, effectiveFrom, values.ToDictionary(v => v.Item, v => v.Value));
            },
            Changed,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(
        int? employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken)
    {
        await using var transaction = await LockOwnerAsync(employeeId, cancellationToken);
        await db.DeleteTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken), version, Changed, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private void Write(
        PayRule? rule, int? employeeId, DateOnly effectiveFrom, IReadOnlyDictionary<PayItem, decimal> values)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (rule is null)
        {
            db.Add(new PayRule
            {
                EmployeeId = employeeId,
                EffectiveFrom = effectiveFrom,
                Values = values,
                CreatedAtUtc = now,
                CreatedByUserId = user.RequiredUserId,
            });
            return;
        }

        rule.Values = values;
        rule.UpdatedAtUtc = now;
        rule.UpdatedByUserId = user.RequiredUserId;
    }

    private Task<PayRule?> FindAsync(int? employeeId, DateOnly effectiveFrom, CancellationToken cancellationToken) =>
        db.Set<PayRule>()
            .FirstOrDefaultAsync(r => r.EmployeeId == employeeId && r.EffectiveFrom == effectiveFrom, cancellationToken);

    /// <summary>Firmanın kuralında kilitlenecek personel yoktur; aynı aya yazan iki isteği benzersiz indeks ve sürüm ayırır.</summary>
    private Task<IDbContextTransaction> LockOwnerAsync(int? employeeId, CancellationToken cancellationToken) =>
        employeeId is { } id
            ? db.LockEmployeeAsync(id, cancellationToken)
            : db.Database.BeginTransactionAsync(cancellationToken);

    private static bool HasValues(PayRule rule, IReadOnlyList<PayRuleValue> values) => ValuesOf(rule).ToHashSet().SetEquals(values);

    private static List<PayRuleValue> ValuesOf(PayRule rule) =>
        [.. rule.Values.OrderBy(v => v.Key).Select(v => new PayRuleValue(v.Key, v.Value))];

    private static ConflictException Changed(bool exists) => new(
        exists
            ? "Bu ay için başka bir kural kayıtlı. Güncel kuralı açıp düzeltin."
            : "Bu kural bu arada silinmiş. Güncel kurallara bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);
}
