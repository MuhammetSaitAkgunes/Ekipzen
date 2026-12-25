namespace Ekipzen.Application.Features.Personnel.Import;

public enum ImportRowStatus
{
    /// <summary>Kaydedilince eklenecek.</summary>
    New,

    /// <summary>Bu aktarımla eklendi.</summary>
    Added,

    /// <summary>Firmada zaten kayıtlı; kartına dokunulmaz.</summary>
    Existing,

    /// <summary>Sorunu var, kaydedilmez.</summary>
    Invalid,
}

/// <summary>Denetimden geçmiş satır.</summary>
/// <param name="RequestId">Aynı aktarımın aynı satırı hep aynı numarayı taşır.</param>
public sealed record ImportEntry(Guid RequestId, EmployeeCard Card);

/// <param name="EmployeeId">Eklenen ya da zaten kayıtlı olan personel.</param>
/// <param name="Note">Zaten kayıtlıysa nereden anlaşıldığı.</param>
public sealed record ImportOutcome(ImportRowStatus Status, int? EmployeeId = null, string? Note = null);

/// <summary>Adresteki firmaya toplu ekleme. Sonuçlar verilen sıradadır.</summary>
public interface IEmployeeImportStore
{
    /// <summary>Şimdi kaydedilse ne olacağı; hiçbir şey yazmaz.</summary>
    Task<IReadOnlyList<ImportOutcome>> CheckAsync(IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken);

    /// <summary>
    /// Firmada olmayanları tek seferde ekler: ya hepsi yazılır ya hiçbiri. Aynı numaralarla yinelenince
    /// ilk seferde eklenenler yeniden eklenmez, eklendi diye döner.
    /// </summary>
    Task<IReadOnlyList<ImportOutcome>> AddAsync(IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken);
}
