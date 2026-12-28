using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

public sealed class PayRuleStore(TenantDbContext db, ICurrentUser user, TimeProvider clock) : IPayRuleStore
{
    public async Task<PayRulesDto> ReadAsync(int? employeeId, CancellationToken cancellationToken)
    {
        var month = TimesheetMonth.Of(clock.TodayInTurkey()).First;
        var contractStart = employeeId is { } id
            ? await db.ReadContractStartAsync(id, month, cancellationToken)
            : DateOnly.MinValue;
        var rules = await db.Set<PayRule>().AsNoTracking()
            .Where(r => r.EmployeeId == null || r.EmployeeId == employeeId)
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(cancellationToken);
        var listed = rules.FindAll(r => r.EmployeeId == employeeId);
        var current = listed.InForce(month, contractStart);
        return new PayRulesDto(
            PayRates.Of(rules, employeeId, month, contractStart).All,
            listed.ConvertAll(r => new PayRuleDto(r.EffectiveFrom, r.Version, r == current, ValuesOf(r))),
            contractStart);
    }

    public async Task SaveAsync(
        int? employeeId, DateOnly effectiveFrom, byte[]? version, IReadOnlyList<PayRuleValue> values,
        CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(employeeId, cancellationToken);
        var rule = await FindAsync(employeeId, effectiveFrom, cancellationToken);

        // Yanıtı ulaşmayan istek yeniden gelir; sonucu zaten yazılmışsa çakışma değildir.
        if (rule is not null && HasValues(rule, values))
        {
            return;
        }

        if (!rule.IsRead(version))
        {
            throw Changed(rule is not null);
        }

        Write(rule, employeeId, effectiveFrom, values.ToDictionary(v => v.Item, v => v.Value));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsDuplicateKey(ex))
        {
            // Okuma ile yazma arasına giren istek bu gönderimin kendisi olabilir.
            db.ChangeTracker.Clear();
            rule = await FindAsync(employeeId, effectiveFrom, cancellationToken);
            if (rule is null || !HasValues(rule, values))
            {
                throw Changed(rule is not null);
            }
        }
    }

    public async Task DeleteAsync(
        int? employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(employeeId, cancellationToken);
        await db.DeleteTermAsync(
            () => FindAsync(employeeId, effectiveFrom, cancellationToken), version, Changed, cancellationToken);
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

    private Task EnsureOwnerAsync(int? employeeId, CancellationToken cancellationToken) =>
        employeeId is { } id ? db.EnsureEmployeeAsync(id, cancellationToken) : Task.CompletedTask;

    private static bool HasValues(PayRule rule, IReadOnlyList<PayRuleValue> values) => ValuesOf(rule).ToHashSet().SetEquals(values);

    private static List<PayRuleValue> ValuesOf(PayRule rule) =>
        [.. rule.Values.OrderBy(v => v.Key).Select(v => new PayRuleValue(v.Key, v.Value))];

    private static ConflictException Changed(bool exists) => new(
        exists
            ? "Bu ay için başka bir kural kayıtlı. Güncel kuralı açıp düzeltin."
            : "Bu kural bu arada silinmiş. Güncel kurallara bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);
}
