using Ekipzen.Domain.Documents;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Seçili firmada zorunlu belgesi eksik ya da süresi dolmuş personel.</summary>
public interface IDocumentGapReader
{
    /// <summary>Eksiği olmayan personel gelmez. Çalışanlar önce, sonra ada göre sıralıdır.</summary>
    Task<IReadOnlyList<EmployeeGapsDto>> ReadAsync(CancellationToken cancellationToken);
}

/// <param name="TerminationDate">Boşsa personel çalışıyordur.</param>
/// <param name="Missing">Tür kodları; adları yanıtın <c>types</c> bölümündedir.</param>
public sealed record EmployeeGapsDto(
    int Id,
    string FirstName,
    string LastName,
    DateOnly? TerminationDate,
    IReadOnlyList<string> Missing,
    IReadOnlyList<ExpiredDocument> Expired);

/// <summary>Zorunlu belge türü. Ad her satırda yinelenmesin diye bir kez gider.</summary>
public sealed record RequiredTypeDto(string Code, string Name)
{
    public static IReadOnlyList<RequiredTypeDto> All { get; } =
        [.. RequiredDocuments.Types.Select(t => new RequiredTypeDto(t.Code, t.Name))];
}
