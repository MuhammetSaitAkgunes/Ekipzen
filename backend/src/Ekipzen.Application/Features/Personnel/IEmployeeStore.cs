using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Personnel;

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
    /// <param name="datesWereWrong">Kişi, biten dönemin tarihlerinin yanlış yazıldığını ayrıca onayladı.</param>
    /// <exception cref="ConflictException">
    /// Kart bu arada değişmiş, TC kimlik numarası başkasında kayıtlı ya da düzeltme onaysız olarak biten bir dönemi siliyor.
    /// </exception>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    Task<EmployeeDto> UpdateAsync(
        int id, byte[] version, EmployeeCard card, bool datesWereWrong, CancellationToken cancellationToken);

    /// <summary>
    /// İşten ayrılmış personeli yeniden işe alır: biten dönem saklanır, kart yeni dönemi anlatır. Aynı
    /// <paramref name="requestId"/> ve aynı kartla yeniden çağrılırsa ikinci bir dönem açmaz.
    /// </summary>
    /// <exception cref="ConflictException">
    /// Personel çalışıyor, kart bu arada değişmiş ya da aynı gönderim başka bir içerikle zaten kaydedilmiş.
    /// </exception>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    Task<EmployeeDto> RehireAsync(
        int id, Guid requestId, byte[] version, EmployeeCard card, CancellationToken cancellationToken);

    /// <summary>Biten dönemin yalnız ayrılış nedenini yazar. Aynı nedenle yeniden çağrılırsa yazmaz.</summary>
    /// <exception cref="ConflictException">Kart bu arada değişmiş.</exception>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel ya da personelin böyle bir dönemi yok.</exception>
    Task<EmployeeDto> CorrectPastReasonAsync(
        int id, int pastEmploymentId, byte[] version, string? reason, CancellationToken cancellationToken);
}

/// <param name="Version">Düzeltirken geri gönderilir.</param>
/// <param name="PastEmployments">Önceki çalışma dönemleri, en yenisi önce. Kartın kendisi en son dönemi anlatır.</param>
public sealed record EmployeeDto(
    int Id, byte[] Version, EmployeeCard Employee, IReadOnlyList<PastEmploymentDto> PastEmployments);

public sealed record PastEmploymentDto(
    int Id,
    DateOnly HireDate,
    DateOnly TerminationDate,
    string? TerminationReason,
    string? JobTitle,
    string? Department,
    string? OccupationCode,
    ContractType? ContractType,
    WorkType? WorkType)
{
    /// <summary>Ayrılış nedeni günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(PastEmploymentDto);
}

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
