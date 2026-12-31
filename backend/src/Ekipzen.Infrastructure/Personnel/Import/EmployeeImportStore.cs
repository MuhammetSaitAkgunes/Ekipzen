using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Infrastructure.Leave;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Personnel.Import;

public sealed class EmployeeImportStore(TenantDbContext db, ImportWriter writer, NationalIdHasher hasher) : IEmployeeImportStore
{
    /// <summary>Her denemeyi boşa çıkaracak kadar üst üste araya girilmesi beklenmez.</summary>
    private const int MaxAttempts = 3;

    public async Task<IReadOnlyList<ImportOutcome>> CheckAsync(
        IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken)
    {
        var registered = await RegisteredAsync(cancellationToken);

        // Kimsenin numarası yoksa özet anahtarı da olmayabilir; önizleme onu üretmez.
        var hashes = registered.HasNationalIds ? await HashAsync(rows, cancellationToken) : new byte[]?[rows.Count];
        var planned = await PlanAsync(rows, hashes, registered, cancellationToken);
        db.ChangeTracker.Clear();
        return planned.ConvertAll(plan => plan.Outcome);
    }

    public async Task<IReadOnlyList<ImportOutcome>> SaveAsync(
        IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken)
    {
        var hashes = await HashAsync(rows, cancellationToken);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await SaveOnceAsync(rows, hashes, cancellationToken);
            }
            catch (DbUpdateException ex) when (attempt < MaxAttempts && SqlErrors.IsDuplicateKey(ex))
            {
                // Okumadan sonra araya giren kayıt: aynı kişi elle eklenmiştir. Kilit yeni satırı durdurmaz.
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task<IReadOnlyList<ImportOutcome>> SaveOnceAsync(
        IReadOnlyList<ImportEntry> rows, IReadOnlyList<byte[]?> hashes, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockAllEmployeesAsync(cancellationToken);
        var planned = await PlanAsync(rows, hashes, await RegisteredAsync(cancellationToken), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return planned.ConvertAll(plan => plan.Outcome with
        {
            Status = plan.Outcome.Status switch
            {
                ImportRowStatus.New => ImportRowStatus.Added,
                ImportRowStatus.Completing => ImportRowStatus.Completed,
                var other => other,
            },
            EmployeeId = plan.Added?.Id ?? plan.Outcome.EmployeeId,
        });
    }

    /// <summary>Her satırı bağlama işler. Sorgu sayısı satır sayısıyla artmaz.</summary>
    private async Task<List<(ImportOutcome Outcome, Employee? Added)>> PlanAsync(
        IReadOnlyList<ImportEntry> rows, IReadOnlyList<byte[]?> hashes, RegisteredEmployees registered, CancellationToken cancellationToken)
    {
        var matches = rows.Zip(registered.FindAll(rows, hashes), hashes).Select(m => (Row: m.First, Match: m.Second, Hash: m.Third)).ToList();
        var people = await ReadPeopleAsync(
            [.. matches.Select(m => m.Match?.SamePersonId).OfType<int>().Distinct()], cancellationToken);
        return matches.ConvertAll(m =>
        {
            if (m.Match is null)
            {
                var (employee, outcome) = writer.Add(m.Row, m.Hash, registered.HasSimilar(m.Row, m.Hash));
                return (outcome, (Employee?)employee);
            }

            return m.Match.SamePersonId is { } id
                ? (writer.Complete(m.Row, m.Hash, people[id], m.Match.Outcome), null)
                : (m.Match.Outcome, null);
        });
    }

    private async Task<Dictionary<int, ImportedPerson>> ReadPeopleAsync(List<int> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var employees = await db.Set<Employee>().Include(e => e.PastEmployments)
            .Where(e => EF.Parameter(ids).Contains(e.Id)).ToListAsync(cancellationToken);
        var wages = (await db.Set<EmployeeWage>().AsNoTracking()
            .Where(w => EF.Parameter(ids).Contains(w.EmployeeId)).ToListAsync(cancellationToken)).ToLookup(w => w.EmployeeId);
        var statuses = (await db.Set<EmployeePayrollStatus>()
            .Where(s => EF.Parameter(ids).Contains(s.EmployeeId)).ToListAsync(cancellationToken)).ToLookup(s => s.EmployeeId);
        var frozen = await db.FrozenMonthsAsync(ids, cancellationToken);
        var leaves = await db.LastLeaveDaysAsync(ids, cancellationToken);
        return employees.ToDictionary(e => e.Id, e => new ImportedPerson(
            e, wages[e.Id], statuses[e.Id], frozen[e.Id], leaves.TryGetValue(e.Id, out var day) ? day : null));
    }

    /// <summary>Yalnız ilk numara veritabanından anahtarı okur; ötekiler bellekte hesaplanır.</summary>
    private async Task<IReadOnlyList<byte[]?>> HashAsync(
        IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken)
    {
        var hashes = new List<byte[]?>(rows.Count);
        foreach (var row in rows)
        {
            hashes.Add(row.Card.NationalId is { } id ? await hasher.HashAsync(id, cancellationToken) : null);
        }

        return hashes;
    }

    /// <remarks>Satır başına sorgu yerine firmanın bütün personeli, şifreli alanlar olmadan bir kez okunur.</remarks>
    private async Task<RegisteredEmployees> RegisteredAsync(CancellationToken cancellationToken) => new(
        await db.Set<Employee>().AsNoTracking()
            .Select(e => new RegisteredEmployee(
                e.Id, e.CreationRequestId, e.NationalIdHash, e.FirstName, e.LastName, e.HireDate, e.TerminationDate,
                e.PastEmployments.Select(p => p.HireDate).ToList()))
            .ToListAsync(cancellationToken));
}
