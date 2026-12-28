using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Leave;

public sealed class WorkPatternStore(TenantDbContext db, ICurrentUser user, TimeProvider clock) : IWorkPatternStore
{
    private IQueryable<WorkPattern> Patterns => db.Set<WorkPattern>().Include(p => p.Days);

    public async Task<IReadOnlyList<WorkPatternDto>> ListAsync(int? employeeId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(employeeId, cancellationToken);
        return (await Patterns.AsNoTracking()
            .Where(p => p.EmployeeId == employeeId)
            .OrderByDescending(p => p.EffectiveFrom)
            .ToListAsync(cancellationToken)).ConvertAll(ToDto);
    }

    public async Task<WorkPatternDto> SaveAsync(
        int? employeeId, DateOnly effectiveFrom, byte[]? version, IReadOnlyList<WorkDay> days,
        CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(employeeId, cancellationToken);
        var pattern = await FindAsync(employeeId, effectiveFrom, cancellationToken);

        // Yanıtı ulaşmayan istek yeniden gelir; sonucu zaten yazılmışsa çakışma değildir.
        if (pattern is not null && HasDays(pattern, days))
        {
            return ToDto(pattern);
        }

        if (!Matches(pattern, version))
        {
            throw Changed(pattern is not null);
        }

        pattern = pattern is null ? Add(employeeId, effectiveFrom) : MarkUpdated(pattern);
        foreach (var day in days)
        {
            pattern.SetDay(day.Day, day.Kind, day.Minutes);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ToDto(pattern);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsDuplicateKey(ex))
        {
            return await ReadConcurrentAsync(employeeId, effectiveFrom, days, cancellationToken);
        }
    }

    public async Task DeleteAsync(int? employeeId, DateOnly effectiveFrom, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(employeeId, cancellationToken);
        if (await FindAsync(employeeId, effectiveFrom, cancellationToken) is { } pattern)
        {
            db.Remove(pattern);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Aynı düzeni aynı anda silen öteki istek önce davrandıysa sonuç istenendir; düzelttiyse silinmez.
                db.ChangeTracker.Clear();
                if (await FindAsync(employeeId, effectiveFrom, cancellationToken) is not null)
                {
                    throw Changed(exists: true);
                }
            }
        }
    }

    /// <summary>Okuma ile yazma arasına giren istek bu gönderimin kendisi olabilir.</summary>
    private async Task<WorkPatternDto> ReadConcurrentAsync(
        int? employeeId, DateOnly effectiveFrom, IReadOnlyList<WorkDay> days, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var pattern = await FindAsync(employeeId, effectiveFrom, cancellationToken);
        return pattern is not null && HasDays(pattern, days) ? ToDto(pattern) : throw Changed(pattern is not null);
    }

    private WorkPattern Add(int? employeeId, DateOnly effectiveFrom)
    {
        var pattern = new WorkPattern
        {
            EmployeeId = employeeId,
            EffectiveFrom = effectiveFrom,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            CreatedByUserId = user.RequiredUserId,
        };
        db.Add(pattern);
        return pattern;
    }

    private WorkPattern MarkUpdated(WorkPattern pattern)
    {
        pattern.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        pattern.UpdatedByUserId = user.RequiredUserId;
        return pattern;
    }

    private Task<WorkPattern?> FindAsync(
        int? employeeId, DateOnly effectiveFrom, CancellationToken cancellationToken) =>
        Patterns.FirstOrDefaultAsync(p => p.EmployeeId == employeeId && p.EffectiveFrom == effectiveFrom, cancellationToken);

    private Task EnsureOwnerAsync(int? employeeId, CancellationToken cancellationToken) =>
        employeeId is { } id ? db.EnsureEmployeeAsync(id, cancellationToken) : Task.CompletedTask;

    private static bool Matches(WorkPattern? pattern, byte[]? version) =>
        pattern is null ? version is null : version is not null && pattern.Version.AsSpan().SequenceEqual(version);

    private static bool HasDays(WorkPattern pattern, IReadOnlyList<WorkDay> days) =>
        DaysOf(pattern).ToHashSet().SetEquals(days);

    private static ConflictException Changed(bool exists) => new(
        exists
            ? "Bu tarihte başka bir çalışma düzeni kayıtlı. Güncel düzeni açıp düzeltin."
            : "Bu çalışma düzeni bu arada silinmiş. Güncel düzenlere bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);

    private static WorkPatternDto ToDto(WorkPattern pattern) => new(pattern.EffectiveFrom, pattern.Version, [.. DaysOf(pattern)]);

    /// <summary>Hafta pazartesi başlar; <see cref="DayOfWeek"/> pazarı sıfır sayar.</summary>
    private static IEnumerable<WorkDay> DaysOf(WorkPattern pattern) => pattern.Days
        .OrderBy(d => ((int)d.Day + 6) % 7)
        .Select(d => new WorkDay(d.Day, d.Kind, d.Minutes));
}
