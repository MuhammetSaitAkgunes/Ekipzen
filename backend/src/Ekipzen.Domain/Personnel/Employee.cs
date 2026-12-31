using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Personnel;

/// <summary>
/// Firmanın bir personeli. İşten ayrılan silinmez, <see cref="TerminationDate"/> yazılır. İş bilgileri süren ya da
/// en son dönemindir, öncekiler <see cref="PastEmployments"/> içindedir. TC kimlik numarası ve IBAN burada açık
/// durmaz: yalnız şifreli hali ve numaranın anahtarlı özeti vardır.
/// </summary>
public sealed class Employee : ITenantScoped
{
    /// <summary>Ayrılış bundan çok ileri alınırsa yazım hatası değil, kişinin dönüp yeniden ayrılması olabilir.</summary>
    private const int OrdinaryCorrectionDays = 30;

    private readonly List<PastEmployment> _pastEmployments = [];

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Formun ya da aktarılan satırın kendi numarası; aynı gönderim ikinci bir personel açamaz.</summary>
    public required Guid CreationRequestId { get; init; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? NationalIdProtected { get; set; }

    /// <summary>Numaranın tamamıyla arama ve mükerrer denetimi için. Anahtarı firmaya özeldir.</summary>
    public byte[]? NationalIdHash { get; set; }

    public DateOnly? BirthDate { get; set; }

    public Gender? Gender { get; set; }

    public EducationLevel? EducationLevel { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public string? Address { get; set; }

    public string? EmergencyContactName { get; set; }

    public string? EmergencyContactPhone { get; set; }

    public DateOnly HireDate { get; set; }

    /// <summary>Son çalışma günü. Boşsa personel çalışıyordur.</summary>
    public DateOnly? TerminationDate { get; set; }

    /// <summary>Ayrılış nedeninin kodu (<see cref="TerminationReasons"/>), şifreli: hastalığı ele verebilir.</summary>
    public string? TerminationReasonProtected { get; set; }

    public string? JobTitle { get; set; }

    public string? Department { get; set; }

    /// <summary>SGK meslek kodu.</summary>
    public string? OccupationCode { get; set; }

    public ContractType? ContractType { get; set; }

    public WorkType? WorkType { get; set; }

    public string? IbanProtected { get; set; }

    /// <summary>SGK sicil numarası, şifreli: birçok listede bu sütunda TC kimlik numarası yazar.</summary>
    public string? InsuranceNumberProtected { get; set; }

    public string? BankName { get; set; }

    /// <summary>Şubenin kodu ya da adı.</summary>
    public string? BankBranch { get; set; }

    /// <summary>IBAN'ı bilinmeyen hesabın numarası; IBAN gibi şifrelidir.</summary>
    public string? BankAccountNumberProtected { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>Önceki çalışma dönemleri. Sorguda istenmediyse (<c>Include</c>) boş görünür.</summary>
    public IReadOnlyList<PastEmployment> PastEmployments => _pastEmployments;

    /// <summary>
    /// Yeni tarihler biten dönemi düzeltmek yerine yok eder mi? Ayrılışın silinmesi, çok ileri alınması ve eskisiyle
    /// hiç kesişmeyen tarihler böyledir: kişi geri dönmüş, form üstüne yazılıyor olabilir.
    /// </summary>
    public bool ErasesFinishedEmployment(DateOnly hireDate, DateOnly? terminationDate) =>
        TerminationDate is { } left
        && (terminationDate is null
            || terminationDate > left.AddDays(OrdinaryCorrectionDays)
            || terminationDate < HireDate
            || hireDate > left);

    /// <summary>
    /// Kişi, o anda açılmış girişiyle bugün girebilir mi? Son çalışma gününden sonra giremez. Yeniden işe alınınca eski
    /// giriş kendiliğinden açılmaz: araya yıllar girmiş, adres el değiştirmiş olabilir; firma yeniden davet eder.
    /// </summary>
    /// <remarks>Saklanmaz, sorulur: ayrılış tarihi düzeltilince sonuç da düzelir. Önceki dönemler okunmuş olmalıdır.</remarks>
    public bool AllowsLogin(DateTime grantedAtUtc, DateOnly today) =>
        (TerminationDate is null || today <= TerminationDate)
        && !PastEmployments.Any(p => p.CreatedAtUtc >= grantedAtUtc);

    /// <summary>Biten dönemi iş bilgileriyle saklar. Ardından satıra yeni dönem yazılır.</summary>
    public void KeepFinishedEmployment(Guid rehireRequestId, DateTime nowUtc, string userId) =>
        _pastEmployments.Add(new PastEmployment
        {
            RehireRequestId = rehireRequestId,
            HireDate = HireDate,
            TerminationDate = TerminationDate
                ?? throw new InvalidOperationException("Çalışan personelin bitmiş dönemi yoktur."),
            TerminationReasonProtected = TerminationReasonProtected,
            JobTitle = JobTitle,
            Department = Department,
            OccupationCode = OccupationCode,
            ContractType = ContractType,
            WorkType = WorkType,
            CreatedAtUtc = nowUtc,
            CreatedByUserId = userId,
        });
}
