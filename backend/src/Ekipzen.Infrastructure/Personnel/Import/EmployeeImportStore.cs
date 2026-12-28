using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Pay;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Personnel.Import;

public sealed class EmployeeImportStore(
    TenantDbContext db,
    EmployeeCardMapper mapper,
    PayrollStatusMapper statusMapper,
    NationalIdHasher hasher,
    ICurrentUser user,
    TimeProvider clock) : IEmployeeImportStore
{
    /// <summary>Her denemeyi boşa çıkaracak kadar üst üste araya girilmesi beklenmez.</summary>
    private const int MaxAttempts = 3;

    public async Task<IReadOnlyList<ImportOutcome>> CheckAsync(
        IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken)
    {
        var registered = await RegisteredAsync(cancellationToken);

        // Kimsenin numarası yoksa özet anahtarı da olmayabilir; önizleme onu üretmez.
        var hashes = registered.HasNationalIds ? await HashAsync(rows, cancellationToken) : new byte[]?[rows.Count];
        return [.. rows.Zip(hashes, (row, hash) => registered.Find(row, hash) ?? new ImportOutcome(ImportRowStatus.New))];
    }

    public async Task<IReadOnlyList<ImportOutcome>> AddAsync(
        IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken)
    {
        var hashes = await HashAsync(rows, cancellationToken);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await AddMissingAsync(rows, hashes, cancellationToken);
            }
            catch (DbUpdateException ex) when (attempt < MaxAttempts && SqlErrors.IsDuplicateKey(ex))
            {
                // Okumadan sonra araya giren kayıt: bu aktarımın kendisi ya da aynı kişinin elle eklenmesi.
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task<IReadOnlyList<ImportOutcome>> AddMissingAsync(
        IReadOnlyList<ImportEntry> rows, IReadOnlyList<byte[]?> hashes, CancellationToken cancellationToken)
    {
        var registered = await RegisteredAsync(cancellationToken);
        var results = rows.Zip(hashes, (row, hash) =>
        {
            var found = registered.Find(row, hash);
            return (Found: found, Added: found is null ? Add(row, hash) : null);
        }).ToList();

        await db.SaveChangesAsync(cancellationToken);
        return results.ConvertAll(result => result.Found ?? new ImportOutcome(ImportRowStatus.Added, result.Added!.Id));
    }

    private Employee Add(ImportEntry row, byte[]? hash)
    {
        var employee = new Employee
        {
            CreationRequestId = row.RequestId,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            CreatedByUserId = user.RequiredUserId,
        };
        mapper.Write(row.Card, hash, employee);
        db.Add(employee);
        if (row.Status is { } values)
        {
            AddStatus(values, employee);
        }

        return employee;
    }

    /// <summary>Dosya tarih söylemez: durum işe girişten beri geçerli sayılır, sonra değişirse yeni ay eklenir.</summary>
    private void AddStatus(PayrollStatusValues values, Employee employee)
    {
        var hired = TimesheetMonth.Of(employee.HireDate).First;
        var status = new EmployeePayrollStatus
        {
            Employee = employee,
            EffectiveFrom = hired < PayItemCatalog.FirstMonth ? PayItemCatalog.FirstMonth : hired,
            CreatedAtUtc = employee.CreatedAtUtc,
            CreatedByUserId = employee.CreatedByUserId,
        };
        statusMapper.Write(values, status);
        db.Add(status);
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
