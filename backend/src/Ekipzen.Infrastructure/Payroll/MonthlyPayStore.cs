using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Closing;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Payroll;

/// <remarks>
/// Tek kişiye yazan işlem ay kilidini paylaşır ve personelin satırını kilitler. Dosya bütün firmaya yazdığı için ay kilidini
/// tek başına tutar; ikisi aynı kişide çakışamaz.
/// </remarks>
public sealed class MonthlyPayStore(
    TenantDbContext db, IClosedMonthReader closedMonths, PayrollRecordMapper mapper, NationalIdHasher hasher, ICurrentUser user,
    TimeProvider clock) : IMonthlyPayStore
{
    private const string NotInMonth = "Bu kişi kapatılan ayda yok.";

    public async Task SaveEntryAsync(
        int employeeId, TimesheetMonth month, byte[]? version, MonthlyPayValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        await EnsureOwnGarnishmentsAsync(employeeId, values, cancellationToken);
        await SaveAsync(
            employeeId, month.First, MonthlyPayRecordKind.Entry, version, isWritten: row => mapper.ReadEntry(row).SameAs(values),
            mapper.Protect(values), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveExternalAsync(
        int employeeId, TimesheetMonth month, byte[]? version, IReadOnlyDictionary<StatementLine, decimal> amounts,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        await SaveAsync(
            employeeId, month.First, MonthlyPayRecordKind.ExternalStatement, version,
            isWritten: row => mapper.ReadExternal(row).ToHashSet().SetEquals(amounts), mapper.Protect(amounts), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ExternalRowOutcome>> ImportExternalAsync(
        TimesheetMonth month, IReadOnlyList<ExternalRow> rows, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.HoldMonthsAsync(cancellationToken);
        await db.EnsurePayrollOpenAsync(month.First, cancellationToken);
        var people = await FindPeopleAsync(month, cancellationToken);
        var outcomes = await MatchAsync(rows, people, cancellationToken);

        var (first, kind) = (month.First, MonthlyPayRecordKind.ExternalStatement);
        var written = await db.Set<MonthlyPayRecord>().Where(r => r.Month == first && r.Kind == kind)
            .ToDictionaryAsync(r => r.EmployeeId, cancellationToken);
        foreach (var (row, outcome) in rows.Zip(outcomes))
        {
            if (outcome.EmployeeId is { } employeeId)
            {
                Write(written.GetValueOrDefault(employeeId), employeeId, first, kind, mapper.Protect(row.Amounts));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return outcomes;
    }

    public async Task<IReadOnlyList<TemplatePerson>> ListPeopleAsync(TimesheetMonth month, CancellationToken cancellationToken) =>
        (await FindPeopleAsync(month, cancellationToken)).ConvertAll(e => new TemplatePerson(e.Id, e.FirstName, e.LastName));

    private async Task<List<ExternalRowOutcome>> MatchAsync(
        IReadOnlyList<ExternalRow> rows, List<Person> people, CancellationToken cancellationToken)
    {
        var byId = people.ToDictionary(p => p.Id);
        var byNationalId = people.Where(p => p.NationalIdHash is not null).ToDictionary(p => Convert.ToHexString(p.NationalIdHash!));
        var names = people.Select(p => TurkishText.Key(p.FullName)).ToHashSet();
        var seen = new HashSet<int>();
        var outcomes = new List<ExternalRowOutcome>();
        foreach (var row in rows)
        {
            var person = await FindAsync(row);
            var (problem, warning) = CheckName(row, person, names);
            problem ??= seen.Add(person!.Id) ? null : "Bu kişi dosyada birden çok satırda; yalnız ilk satırı alındı.";
            outcomes.Add(problem is null ? new(person!.Id, null, warning) : new(null, problem));
        }

        return outcomes;

        async Task<Person?> FindAsync(ExternalRow row) => row.NationalId is { } nationalId
            ? await FindByNationalIdAsync(nationalId)
            : byId.GetValueOrDefault(row.EmployeeId!.Value);

        // Özetin anahtarı bir kez okunur, sonraki satırlar veritabanına gitmez.
        async Task<Person?> FindByNationalIdAsync(string nationalId) =>
            byNationalId.Count > 0 && await hasher.FindHashAsync(nationalId, cancellationToken) is { } hash
                ? byNationalId.GetValueOrDefault(Convert.ToHexString(hash))
                : null;
    }

    /// <summary>
    /// Personel no ile bulunan kişinin adı tutmalıdır. TC kesindir ve ad başka programda farklı yazılmış olabilir; ama ad ayın
    /// başka bir kişisininse sütunlar kaymış olabilir, tutar kimseye yazılmaz.
    /// </summary>
    /// <param name="row">Dosyadaki satır.</param>
    /// <param name="person">Satırın gösterdiği kişi.</param>
    /// <param name="names">Aydaki herkesin adı.</param>
    private static (string? Problem, string? Warning) CheckName(ExternalRow row, Person? person, HashSet<string> names)
    {
        if (person is null)
        {
            return (NotInMonth, null);
        }

        var name = TurkishText.Key(row.FullName);
        if (row.FullName is null || name == TurkishText.Key(person.FullName))
        {
            return (null, null);
        }

        return (row.NationalId is null, names.Contains(name)) switch
        {
            (true, _) => ("Personel no ile ad birbirini tutmuyor.", null),
            (_, true) => ("TC kimlik no ile ad ayrı kişileri gösteriyor.", null),
            _ => (null, "TC kimlik noya göre yazıldı, ama dosyadaki ad kayıttakinden farklı. Doğru kişi olduğunu denetleyin."),
        };
    }

    private async Task<List<Person>> FindPeopleAsync(TimesheetMonth month, CancellationToken cancellationToken)
    {
        var closed = await closedMonths.FindAsync(month, cancellationToken)
            ?? throw new ConflictException("Ay kapalı değil. Bordro karşılaştırması ay kapanınca yapılır.", ErrorCodes.MonthNotClosed);
        var ids = closed.Employments.Select(e => e.EmployeeId).Distinct().ToList();
        return await db.Set<Employee>().AsNoTracking().Where(e => ids.Contains(e.Id))
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
            .Select(e => new Person(e.Id, e.FirstName, e.LastName, e.NationalIdHash)).ToListAsync(cancellationToken);
    }

    /// <summary>Kişinin kilidi altında yazar. Yanıtı ulaşmayan istek yeniden gelirse ikinci kez yazmaz.</summary>
    private async Task SaveAsync(
        int employeeId, DateOnly month, MonthlyPayRecordKind kind, byte[]? version, Func<MonthlyPayRecord, bool> isWritten,
        string valuesProtected, CancellationToken cancellationToken)
    {
        await db.EnsurePayrollOpenAsync(month, cancellationToken);
        var stored = await db.Set<MonthlyPayRecord>()
            .FirstOrDefaultAsync(r => r.EmployeeId == employeeId && r.Month == month && r.Kind == kind, cancellationToken);
        if (stored is not null && isWritten(stored))
        {
            return;
        }

        if (stored is null ? version is not null : version is null || !stored.Version.AsSpan().SequenceEqual(version))
        {
            throw new ConflictException(
                "Bu kayıt siz düzeltirken değiştirildi. Güncel haline bakıp düzeltmenizi yeniden yapın.", ErrorCodes.RecordChanged);
        }

        Write(stored, employeeId, month, kind, valuesProtected);
        await db.SaveChangesAsync(cancellationToken);
    }

    private void Write(MonthlyPayRecord? stored, int employeeId, DateOnly month, MonthlyPayRecordKind kind, string valuesProtected)
    {
        var (now, userId) = (clock.GetUtcNow().UtcDateTime, user.RequiredUserId);
        if (stored is null)
        {
            db.Add(new MonthlyPayRecord
            {
                EmployeeId = employeeId, Month = month, Kind = kind, ValuesProtected = valuesProtected, UpdatedAtUtc = now,
                UpdatedByUserId = userId,
            });
            return;
        }

        (stored.ValuesProtected, stored.UpdatedAtUtc, stored.UpdatedByUserId) = (valuesProtected, now, userId);
    }

    private async Task EnsureOwnGarnishmentsAsync(int employeeId, MonthlyPayValues values, CancellationToken cancellationToken)
    {
        var ids = values.PaidDebts.Select(d => d.GarnishmentId).ToList();
        if (ids.Count > 0
            && await db.Set<Garnishment>().CountAsync(g => g.EmployeeId == employeeId && ids.Contains(g.Id), cancellationToken) < ids.Count)
        {
            throw new ValidationException([new ValidationFailure(
                $"{nameof(SaveMonthlyEntryCommand.Values)}.{nameof(MonthlyPayValues.PaidDebts)}", "İcra dosyası bu personelde kayıtlı değil.")]);
        }
    }

    private sealed record Person(int Id, string FirstName, string LastName, byte[]? NationalIdHash)
    {
        public string FullName => $"{FirstName} {LastName}";

        public override string ToString() => $"{nameof(Person)} {Id}";
    }
}
