using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Closing;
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
    StatementTaxBases taxBases, TimeProvider clock) : IMonthlyPayStore
{
    private const string ContradictingTaxBases =
        "Yıl içi vergi matrahı bu ayınkinden küçük yazılmış; önceki ayların matrahı bulunamadı, ayın girdilerindekine dokunulmadı.";

    private const string NotInMonth = "Bu kişi kapatılan ayda yok.";

    public async Task SaveEntryAsync(
        int employeeId, TimesheetMonth month, byte[]? version, MonthlyPayValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        await EnsureOwnGarnishmentsAsync(employeeId, values, cancellationToken);
        await SaveAsync(
            employeeId, month.First, MonthlyPayRecordKind.Entry, version,
            compose: stored =>
            {
                var earlier = mapper.ReadEntry(stored);
                var entered = values.EnteredOver(earlier);
                return stored is not null && earlier.SameAs(entered) ? null : mapper.Protect(entered);
            },
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveExternalAsync(
        int employeeId, TimesheetMonth month, byte[]? version, IReadOnlyDictionary<StatementLine, decimal> amounts,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        await SaveAsync(
            employeeId, month.First, MonthlyPayRecordKind.ExternalStatement, version,
            compose: stored => stored is not null && mapper.ReadExternal(stored).ToHashSet().SetEquals(amounts) ? null : mapper.Protect(amounts),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ExternalRowOutcome>> ImportExternalAsync(
        TimesheetMonth month, IReadOnlyList<ExternalRow> rows, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.HoldMonthsAsync(cancellationToken);
        await db.EnsurePayrollOpenAsync(month.First, cancellationToken);
        var closed = await ReadClosedAsync(month, cancellationToken);
        var (outcomes, repeated) = await MatchAsync(rows, await FindPeopleAsync(closed, cancellationToken), cancellationToken);
        var statements = rows.Zip(outcomes).Where(r => r.Second.EmployeeId is not null)
            .ToDictionary(r => r.Second.EmployeeId!.Value, r => r.First.Amounts);
        var decisions = await WriteAsync(closed, statements, repeated, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return outcomes.ConvertAll(outcome => outcome.EmployeeId is { } id
            ? outcome with
            {
                TaxBase = decisions.GetValueOrDefault(id)?.Report,
                Warnings = EarlierTaxBaseReader.Contradicts(statements[id]) ? [.. outcome.Warnings, ContradictingTaxBases] : outcome.Warnings,
            }
            : outcome);
    }

    /// <summary>Kişilerin dökümünü ve ondan çıkan önceki matrahı yazar. Değişmeyen girdiye dokunmaz, sürümü eskimesin.</summary>
    private async Task<IReadOnlyDictionary<int, TaxBaseDecision>> WriteAsync(
        ClosedMonth closed, Dictionary<int, IReadOnlyDictionary<StatementLine, decimal>> statements, HashSet<int> repeated,
        CancellationToken cancellationToken)
    {
        var month = closed.Month.First;
        var ids = statements.Keys.ToList();
        var stored = await db.Set<MonthlyPayRecord>().Where(r => r.Month == month && ids.Contains(r.EmployeeId))
            .ToDictionaryAsync(r => (r.EmployeeId, r.Kind), cancellationToken);
        foreach (var (id, amounts) in statements)
        {
            Write(Stored(id, MonthlyPayRecordKind.ExternalStatement), id, month, MonthlyPayRecordKind.ExternalStatement, mapper.Protect(amounts));
        }

        var entries = ids.ToDictionary(id => id, id => mapper.ReadEntry(Stored(id, MonthlyPayRecordKind.Entry)));
        var decisions = await taxBases.DecideAsync(closed, statements, repeated, entries, cancellationToken);
        foreach (var (id, decision) in decisions.Where(d => !d.Value.Entry.SameAs(entries[d.Key])))
        {
            Write(Stored(id, MonthlyPayRecordKind.Entry), id, month, MonthlyPayRecordKind.Entry, mapper.Protect(decision.Entry));
        }

        return decisions;

        MonthlyPayRecord? Stored(int id, MonthlyPayRecordKind kind) => stored.GetValueOrDefault((id, kind));
    }

    public async Task<IReadOnlyList<TemplatePerson>> ListPeopleAsync(TimesheetMonth month, CancellationToken cancellationToken) =>
        (await FindPeopleAsync(await ReadClosedAsync(month, cancellationToken), cancellationToken)).ConvertAll(e => new TemplatePerson(e.Id, e.FirstName, e.LastName));

    /// <returns>Satırların sonucu ve dosyada birden çok satırı olan kişiler; öteki satır okunamamış da olabilir.</returns>
    private async Task<(List<ExternalRowOutcome> Outcomes, HashSet<int> Repeated)> MatchAsync(
        IReadOnlyList<ExternalRow> rows, List<Person> people, CancellationToken cancellationToken)
    {
        var byId = people.ToDictionary(p => p.Id);
        var byNationalId = people.Where(p => p.NationalIdHash is not null).ToDictionary(p => Convert.ToHexString(p.NationalIdHash!));
        var found = new List<Person?>();
        foreach (var row in rows)
        {
            found.Add(await FindAsync(row));
        }

        return Decide([.. rows.Zip(found)], people.Select(p => TurkishText.Key(p.FullName)).ToHashSet());

        async Task<Person?> FindAsync(ExternalRow row) => row.NationalId is { } nationalId
            ? await FindByNationalIdAsync(nationalId)
            : byId.GetValueOrDefault(row.EmployeeId ?? 0);

        // Özetin anahtarı bir kez okunur, sonraki satırlar veritabanına gitmez.
        async Task<Person?> FindByNationalIdAsync(string nationalId) =>
            byNationalId.Count > 0 && await hasher.FindHashAsync(nationalId, cancellationToken) is { } hash
                ? byNationalId.GetValueOrDefault(Convert.ToHexString(hash))
                : null;
    }

    private static (List<ExternalRowOutcome> Outcomes, HashSet<int> Repeated) Decide(
        IReadOnlyList<(ExternalRow Row, Person? Person)> rows, HashSet<string> names)
    {
        var (written, seen, repeated) = (new HashSet<int>(), new HashSet<int>(), new HashSet<int>());
        var outcomes = new List<ExternalRowOutcome>();
        foreach (var (row, person) in rows)
        {
            var (mismatch, warning) = CheckName(row, person, names);
            if (mismatch is null && !seen.Add(person!.Id))
            {
                repeated.Add(person.Id);
            }

            var problem = row.Problem ?? mismatch
                ?? (written.Add(person!.Id) ? null : "Bu kişi dosyada birden çok satırda; yalnız ilk satırı alındı.");
            outcomes.Add(problem is null ? new(person!.Id, null, warning is null ? [] : [warning]) : new(null, problem, []));
        }

        return (outcomes, repeated);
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

    private async Task<ClosedMonth> ReadClosedAsync(TimesheetMonth month, CancellationToken cancellationToken) =>
        await closedMonths.FindAsync(month, cancellationToken)
            ?? throw new ConflictException("Ay kapalı değil. Bordro karşılaştırması ay kapanınca yapılır.", ErrorCodes.MonthNotClosed);

    private async Task<List<Person>> FindPeopleAsync(ClosedMonth closed, CancellationToken cancellationToken)
    {
        var ids = closed.Employments.Select(e => e.EmployeeId).Distinct().ToList();
        return await db.Set<Employee>().AsNoTracking().Where(e => ids.Contains(e.Id))
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ThenBy(e => e.Id)
            .Select(e => new Person(e.Id, e.FirstName, e.LastName, e.NationalIdHash)).ToListAsync(cancellationToken);
    }

    /// <summary>Kişinin kilidi altında yazar. Yanıtı ulaşmayan istek yeniden gelirse ikinci kez yazmaz.</summary>
    /// <param name="employeeId">Kişi.</param>
    /// <param name="month">Ayın ilk günü.</param>
    /// <param name="kind">Kaydın türü.</param>
    /// <param name="version">Kişinin gördüğü sürüm.</param>
    /// <param name="compose">Kayıttan yazılacak şifreli metni çıkarır; aynısı zaten yazılıysa <c>null</c>.</param>
    /// <param name="cancellationToken">İptal.</param>
    private async Task SaveAsync(
        int employeeId, DateOnly month, MonthlyPayRecordKind kind, byte[]? version, Func<MonthlyPayRecord?, string?> compose,
        CancellationToken cancellationToken)
    {
        await db.EnsurePayrollOpenAsync(month, cancellationToken);
        var stored = await db.Set<MonthlyPayRecord>()
            .FirstOrDefaultAsync(r => r.EmployeeId == employeeId && r.Month == month && r.Kind == kind, cancellationToken);
        if (compose(stored) is not { } valuesProtected)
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
