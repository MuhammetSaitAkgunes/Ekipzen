using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Leave;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Personnel;

public sealed class EmployeeStore(
    TenantDbContext db,
    EmployeeCardMapper mapper,
    NationalIdHasher hasher,
    ICurrentUser user,
    TimeProvider clock) : IEmployeeStore
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Kart her zaman önceki dönemleriyle okunur; kesişme denetimi onlara bakar.</summary>
    private IQueryable<Employee> Cards => db.Set<Employee>().Include(e => e.PastEmployments);

    public async Task<PagedResult<EmployeeListItemDto>> SearchAsync(
        SearchEmployeesQuery query, CancellationToken cancellationToken)
    {
        var employees = await MatchAsync(query, cancellationToken);
        var total = await employees.CountAsync(cancellationToken);
        var items = await employees
            .OrderBy(e => e.TerminationDate != null)
            .ThenBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .ThenBy(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(e => new EmployeeListItemDto(
                e.Id, e.FirstName, e.LastName, e.JobTitle, e.Department, e.HireDate, e.TerminationDate,
                e.NationalIdHash != null))
            .ToListAsync(cancellationToken);

        return new PagedResult<EmployeeListItemDto>(items, total, query.Page, query.PageSize);
    }

    public async Task<EmployeeDto> GetAsync(int id, CancellationToken cancellationToken) =>
        ToDto(await FindAsync(id, cancellationToken));

    public async Task<EmployeeDto> CreateAsync(Guid requestId, EmployeeCard card, CancellationToken cancellationToken)
    {
        var hash = await HashAsync(card, cancellationToken);
        if (await FindSubmittedAsync(requestId, card, hash, cancellationToken) is { } submitted)
        {
            return submitted;
        }

        var employee = new Employee
        {
            CreationRequestId = requestId,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        };
        mapper.Write(card, hash, employee);
        db.Add(employee);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ToDto(employee);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            // Denetimden sonra araya giren istek: ya bu gönderimin kendisi ya da aynı numaralı başka bir kart.
            db.ChangeTracker.Clear();
            if (await FindSubmittedAsync(requestId, card, hash, cancellationToken) is { } concurrent)
            {
                return concurrent;
            }

            throw;
        }
    }

    public async Task<EmployeeDto> UpdateAsync(
        int id, byte[] version, EmployeeCard card, bool datesWereWrong, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(id, cancellationToken);

        // Yanıtı ulaşmayan düzeltme eski sürümle yeniden gelir; sonucu zaten yazılmışsa çakışma değildir.
        if (mapper.Read(employee) == card)
        {
            return ToDto(employee);
        }

        EnsureUnchanged(employee, version);
        if (!datesWereWrong && employee.ErasesFinishedEmployment(card.HireDate!.Value, card.TerminationDate))
        {
            throw new ConflictException(
                "Bu değişiklik biten çalışma dönemini değiştirir ya da siler. Kaydedilmedi.", ErrorCodes.ErasesFinishedEmployment);
        }

        if ((employee.HireDate, employee.TerminationDate) == (card.HireDate!.Value, card.TerminationDate))
        {
            return await WriteAsync(employee, card, rehireRequestId: null, cancellationToken);
        }

        // Kilit, denetimden sonra yeni tarihlerin dışına izin girilmesini önler.
        await using var transaction = await db.LockEmployeeAsync(id, cancellationToken);
        await EnsureKeepsLeavesAsync(employee, card, cancellationToken);
        var written = await WriteAsync(employee, card, rehireRequestId: null, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return written;
    }

    public async Task<EmployeeDto> RehireAsync(
        int id, Guid requestId, byte[] version, EmployeeCard card, CancellationToken cancellationToken)
    {
        try
        {
            var employee = await FindAsync(id, cancellationToken);
            EnsureUnchanged(employee, version);
            if (employee.TerminationDate is null)
            {
                throw new ConflictException("Bu personel zaten çalışıyor, yeniden işe alınamaz.", recordId: id);
            }

            return await WriteAsync(employee, card, requestId, cancellationToken);
        }
        catch (ConflictException)
        {
            // Kartı değiştiren bu gönderimin kendisi olabilir: yanıtı ulaşmamış ya da aynı anda ikinci kez gelmiştir.
            db.ChangeTracker.Clear();
            if (await FindRehiredAsync(id, requestId, card, cancellationToken) is { } submitted)
            {
                return submitted;
            }

            throw;
        }
    }

    public async Task<EmployeeDto> CorrectPastReasonAsync(
        int id, int pastEmploymentId, byte[] version, string? reason, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(id, cancellationToken);
        var past = employee.PastEmployments.FirstOrDefault(p => p.Id == pastEmploymentId)
            ?? throw new NotFoundException("Çalışma dönemi bulunamadı.");
        if (mapper.Read(past).TerminationReason == reason)
        {
            return ToDto(employee);
        }

        EnsureUnchanged(employee, version);
        mapper.WriteReason(reason, past);

        // Dönemin kendi sürümü yoktur; kartın satırı da yazılır ki iki düzeltme onun sürümünde karşılaşsın.
        employee.UpdatedAtUtc = Now;
        employee.UpdatedByUserId = user.RequiredUserId;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ToDto(employee);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed(id);
        }
    }

    /// <param name="employee">Önceki dönemleriyle okunmuş satır.</param>
    /// <param name="card">Doğrulanmış kart.</param>
    /// <param name="rehireRequestId">Doluysa biten dönem saklanır, kart yeni dönemi anlatır.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    private async Task<EmployeeDto> WriteAsync(
        Employee employee, EmployeeCard card, Guid? rehireRequestId, CancellationToken cancellationToken)
    {
        var hash = await HashAsync(card, cancellationToken);
        await EnsureNationalIdIsFreeAsync(hash, employee.Id, cancellationToken);

        if (rehireRequestId is { } requestId)
        {
            employee.KeepFinishedEmployment(requestId, Now, user.RequiredUserId);
        }

        EnsureFollowsPastEmployments(employee, card);
        mapper.Write(card, hash, employee);
        employee.UpdatedAtUtc = Now;
        employee.UpdatedByUserId = user.RequiredUserId;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ToDto(employee);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed(employee.Id);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            await EnsureNationalIdIsFreeAsync(hash, employee.Id, cancellationToken);
            if (rehireRequestId is null)
            {
                throw;
            }

            // Tek başka benzersiz değer gönderimin numarasıdır: bu form başka bir personelde kaydedilmiş.
            throw Changed(employee.Id);
        }
    }

    private static void EnsureUnchanged(Employee employee, byte[] version)
    {
        if (!employee.Version.AsSpan().SequenceEqual(version))
        {
            throw Changed(employee.Id);
        }
    }

    /// <summary>
    /// Dönemler kesişemez. Aynı personele yazan iki istek satırın sürümünde karşılaşır; denetimden sonra araya dönem giremez.
    /// </summary>
    private static void EnsureFollowsPastEmployments(Employee employee, EmployeeCard card)
    {
        if (employee.PastEmployments.Max(p => (DateOnly?)p.TerminationDate) is { } last && card.HireDate <= last)
        {
            throw new ValidationException([new ValidationFailure(
                $"{nameof(EmployeeDto.Employee)}.{nameof(EmployeeCard.HireDate)}",
                $"İşe giriş, önceki dönemin son çalışma gününden ({last:dd.MM.yyyy}) sonra olmalı.")]);
        }
    }

    private async Task EnsureKeepsLeavesAsync(Employee employee, EmployeeCard card, CancellationToken cancellationToken)
    {
        var before = employee.PastEmployments.Max(p => (DateOnly?)p.TerminationDate);
        if (await db.AnyLeaveOutsideAsync(
            employee.Id, before, card.HireDate!.Value, card.TerminationDate, cancellationToken))
        {
            throw new ConflictException(
                "Yeni tarihlerin dışında izin kaydı kalıyor. Önce o izinleri iptal edin; açılış ya da düzeltme varsa tersini aynı güne yazın.",
                ErrorCodes.LeavesOutsideEmployment,
                employee.Id);
        }
    }

    /// <summary>Bu gönderimle yeniden işe alınmışsa onun sonucu, alınmamışsa <c>null</c>.</summary>
    private async Task<EmployeeDto?> FindRehiredAsync(
        int id, Guid requestId, EmployeeCard card, CancellationToken cancellationToken)
    {
        var employee = await Cards.AsNoTracking().FirstOrDefaultAsync(
            e => e.PastEmployments.Any(p => p.RehireRequestId == requestId), cancellationToken);
        if (employee is null)
        {
            return null;
        }

        return employee.Id == id && mapper.Read(employee) == card ? ToDto(employee) : throw AlreadySubmitted(employee);
    }

    private static ConflictException Changed(int id) => new(
        "Bu kart siz düzeltirken başkası tarafından değiştirildi. Güncel kartı açıp düzeltmenizi yeniden yapın.",
        ErrorCodes.RecordChanged,
        id);

    private async Task<IQueryable<Employee>> MatchAsync(SearchEmployeesQuery query, CancellationToken cancellationToken)
    {
        var employees = db.Set<Employee>().AsNoTracking();
        employees = query.Status switch
        {
            EmploymentStatus.Active => employees.Where(e => e.TerminationDate == null),
            EmploymentStatus.Left => employees.Where(e => e.TerminationDate != null),
            _ => employees,
        };

        if (query.NationalId() is { } nationalId)
        {
            var hash = await hasher.FindHashAsync(nationalId, cancellationToken);
            return hash is null ? employees.Where(_ => false) : employees.Where(e => e.NationalIdHash == hash);
        }

        // Büyük küçük harf ve i/İ, ı/I eşliği veritabanının Turkish_CI_AS harmanlamasından gelir.
        return (query.Search?.Split(' ') ?? []).Aggregate(
            employees, (found, word) => found.Where(e => (e.FirstName + " " + e.LastName).Contains(word)));
    }

    private async Task<Employee> FindAsync(int id, CancellationToken cancellationToken) =>
        await Cards.FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
        ?? throw new NotFoundException("Personel bulunamadı.");

    private async Task<byte[]?> HashAsync(EmployeeCard card, CancellationToken cancellationToken) =>
        card.NationalId is null ? null : await hasher.HashAsync(card.NationalId, cancellationToken);

    /// <summary>Bu gönderim daha önce kaydedilmişse onun sonucu, kaydedilmemişse <c>null</c>.</summary>
    /// <exception cref="ConflictException">Gönderim başka içerikle kaydedilmiş ya da TC başka bir kartta.</exception>
    private async Task<EmployeeDto?> FindSubmittedAsync(
        Guid requestId, EmployeeCard card, byte[]? hash, CancellationToken cancellationToken)
    {
        var employee = await Cards.AsNoTracking()
            .FirstOrDefaultAsync(e => e.CreationRequestId == requestId, cancellationToken)
            ?? await FindHolderAsync(hash, exceptId: null, cancellationToken);
        if (employee is null)
        {
            return null;
        }

        // Aynı gönderimin ilki iki okumanın arasında yazılmış olabilir; kişinin kendi kartı mükerrer değildir.
        if (employee.CreationRequestId != requestId)
        {
            throw NationalIdInUse(employee);
        }

        if (mapper.Read(employee) == card)
        {
            return ToDto(employee);
        }

        throw AlreadySubmitted(employee);
    }

    /// <summary>Sessizce ilkini dönmek, kişinin sonradan yaptığı düzeltmeyi kaydedilmiş gösterirdi.</summary>
    private static ConflictException AlreadySubmitted(Employee employee) => new(
        $"Bu form daha önce kaydedildi: {NameOf(employee)}. Son değişiklikleriniz kaydedilmedi, kartı açıp düzeltin.",
        ErrorCodes.AlreadySubmitted,
        employee.Id);

    private async Task EnsureNationalIdIsFreeAsync(byte[]? hash, int exceptId, CancellationToken cancellationToken)
    {
        if (await FindHolderAsync(hash, exceptId, cancellationToken) is { } holder)
        {
            throw NationalIdInUse(holder);
        }
    }

    /// <summary>Numaranın yazılı olduğu kart. Kartta numara yoksa (<paramref name="hash"/> boş) <c>null</c>.</summary>
    private async Task<Employee?> FindHolderAsync(byte[]? hash, int? exceptId, CancellationToken cancellationToken) =>
        hash is null
            ? null
            : await db.Set<Employee>().AsNoTracking()
                .FirstOrDefaultAsync(e => e.NationalIdHash == hash && e.Id != exceptId, cancellationToken);

    private static ConflictException NationalIdInUse(Employee holder) => new(
        $"Bu TC kimlik numarasıyla kayıtlı bir personel var: {NameOf(holder)}"
        + (holder.TerminationDate is null ? "." : " (işten ayrılmış). Geri döndüyse kartını açıp yeniden işe alın."),
        ErrorCodes.NationalIdInUse,
        holder.Id);

    private static string NameOf(Employee employee) => $"{employee.FirstName} {employee.LastName}";

    private EmployeeDto ToDto(Employee employee) => new(
        employee.Id,
        employee.Version,
        mapper.Read(employee),
        [.. employee.PastEmployments.OrderByDescending(p => p.HireDate).Select(mapper.Read)]);
}
