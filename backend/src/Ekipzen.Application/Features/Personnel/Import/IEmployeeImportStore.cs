using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Application.Features.Personnel.Import;

public enum ImportRowStatus
{
    /// <summary>Kaydedilince eklenecek.</summary>
    New,

    /// <summary>Bu aktarımla eklendi.</summary>
    Added,

    /// <summary>Firmada kayıtlı; kaydedilince boş bilgileri dolacak.</summary>
    Completing,

    /// <summary>Boş bilgileri bu aktarımla doldu.</summary>
    Completed,

    /// <summary>Firmada zaten kayıtlı ve yazılacak bir şey yok ya da kim olduğu kesin değil; hiçbir şeyi değişmez.</summary>
    Existing,

    /// <summary>Sorunu var, kaydedilmez.</summary>
    Invalid,
}

/// <summary>Denetimden geçmiş satır.</summary>
/// <param name="RequestId">Aynı aktarımın aynı satırı hep aynı numarayı taşır.</param>
/// <param name="Card">Personelin kartı.</param>
/// <param name="Status">Sigorta ve vergi durumu; dosyada yoksa boş.</param>
public sealed record ImportEntry(Guid RequestId, EmployeeCard Card, PayrollStatusValues? Status = null)
{
    /// <summary>Dosyadan ücret alınmıyorsa boş.</summary>
    public ImportWage? Wage { get; init; }

    /// <summary>
    /// Dosyada aynı adla aynı gün işe giren başka satır var. Kayıtlı kişi yalnız adından tanınıyorsa hangisi olduğu
    /// bilinemez.
    /// </summary>
    public bool HasNamesake { get; init; }

    public override string ToString() => nameof(ImportEntry);
}

/// <param name="EffectiveFrom">Geçerli olduğu ilk gün.</param>
public sealed record WrittenWage(DateOnly EffectiveFrom, WageTerms Terms)
{
    public override string ToString() => nameof(WrittenWage);
}

/// <param name="EmployeeId">Eklenen ya da zaten kayıtlı olan personel. Kim olduğu kesin değilse boş.</param>
/// <param name="Note">Zaten kayıtlıysa nereden anlaşıldığı.</param>
public sealed record ImportOutcome(ImportRowStatus Status, int? EmployeeId = null, string? Note = null)
{
    /// <summary>Yazılan alanlar; ücret ayrıdır.</summary>
    public IReadOnlyList<ImportField> Written { get; init; } = [];

    /// <summary>Dosyada kayıtlıdan farklı olan ve alınmayan alanlar.</summary>
    public IReadOnlyList<ImportField> Differences { get; init; } = [];

    public WrittenWage? Wage { get; init; }

    /// <summary>Dosyada olup yazılamayanlar ve bakılması gerekenler.</summary>
    public IReadOnlyList<ImportIssue> Notices { get; init; } = [];

    public override string ToString() => $"{nameof(ImportOutcome)} {Status}";
}

/// <summary>Adresteki firmaya toplu ekleme ve tamamlama. Sonuçlar verilen sıradadır.</summary>
public interface IEmployeeImportStore
{
    /// <summary>Şimdi kaydedilse ne olacağı; hiçbir şey yazmaz.</summary>
    Task<IReadOnlyList<ImportOutcome>> CheckAsync(IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken);

    /// <summary>
    /// Firmada olmayanları ekler, kayıtlı olanların yalnız boş bilgilerini doldurur: ya hepsi yazılır ya hiçbiri. Aynı
    /// numaralarla yinelenince ilk seferde eklenenler yeniden eklenmez, eklendi diye döner.
    /// </summary>
    /// <exception cref="ConflictException">Başka bir aktarım sürüyor ya da bir ay kapatılıyor.</exception>
    Task<IReadOnlyList<ImportOutcome>> SaveAsync(IReadOnlyList<ImportEntry> rows, CancellationToken cancellationToken);
}
