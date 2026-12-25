using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Personnel;

/// <summary>Adresteki firmanın personeli. TC ve IBAN'ın şifrelenmesi ve özeti bunun arkasında kalır.</summary>
public interface IEmployeeStore
{
    Task<PagedResult<EmployeeListItemDto>> SearchAsync(SearchEmployeesQuery query, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    Task<EmployeeDto> GetAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Aynı <paramref name="requestId"/> ve aynı kartla yeniden çağrılırsa ikinci bir personel açmaz, ilkini döner.
    /// </summary>
    /// <exception cref="ConflictException">
    /// TC kimlik numarası kayıtlı ya da aynı gönderim başka bir içerikle zaten kaydedilmiş.
    /// </exception>
    Task<EmployeeDto> CreateAsync(Guid requestId, EmployeeCard card, CancellationToken cancellationToken);

    /// <param name="version">Kartın okunduğu andaki sürümü.</param>
    /// <exception cref="ConflictException">Kart bu arada değişmiş ya da TC kimlik numarası başkasında kayıtlı.</exception>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    Task<EmployeeDto> UpdateAsync(int id, byte[] version, EmployeeCard card, CancellationToken cancellationToken);
}

/// <param name="Version">Düzeltirken geri gönderilir.</param>
public sealed record EmployeeDto(int Id, byte[] Version, EmployeeCard Employee);

/// <summary>Listede TC'nin kendisi yoktur, yalnız girilip girilmediği görünür.</summary>
/// <param name="TerminationDate">Boşsa personel çalışıyordur.</param>
public sealed record EmployeeListItemDto(
    int Id,
    string FirstName,
    string LastName,
    string? JobTitle,
    string? Department,
    DateOnly HireDate,
    DateOnly? TerminationDate,
    bool HasNationalId);
