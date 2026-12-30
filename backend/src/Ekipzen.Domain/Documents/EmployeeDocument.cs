using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Documents;

/// <summary>
/// Personelin özlük dosyasındaki bir belge. Dosyanın kendisi diskte şifreli durur. Yanlış belge silinmez, geri çekilir:
/// listelerden düşer, ama kaydı ve dosyası kalır. Yalnız saklama süresi dolan belge, firma yetkilisinin onayıyla silinir. Dosyanın adı, açıklama ve geri çekme nedeni kimlik numarası ya da
/// sağlık bilgisi içerebildiği için şifrelidir.
/// </summary>
public sealed class EmployeeDocument : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    /// <summary>Yükleme formunun kendi numarası; aynı gönderim ikinci bir belge açamaz.</summary>
    public required Guid UploadRequestId { get; init; }

    /// <summary><see cref="DocumentCatalog"/> içindeki kod.</summary>
    public string TypeCode { get; set; } = string.Empty;

    /// <summary>Boşsa belgenin süresi izlenmez.</summary>
    public DateOnly? ExpiresOn { get; set; }

    public string? DescriptionProtected { get; set; }

    public required string FileNameProtected { get; set; }

    /// <summary>Diskteki dosyanın adı; kişinin verdiği adla ilgisi yoktur.</summary>
    public required Guid FileId { get; init; }

    public required int SizeBytes { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserId { get; set; }

    /// <summary>Doluysa belge geri çekilmiştir; eksik belge ve süre listelerinde sayılmaz.</summary>
    public DateTime? WithdrawnAtUtc { get; private set; }

    public string? WithdrawnByUserId { get; private set; }

    public string? WithdrawalReasonProtected { get; private set; }

    /// <summary>
    /// Doluysa belge kalıcı olarak silinmiştir. Satır yalnız ona bağlı kayıtlar (erişim kaydı gibi) için durur; hiçbir sorgu
    /// ayrıca istemedikçe onu görmez.
    /// </summary>
    public DateTime? ErasedAtUtc { get; private set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];

    public void Withdraw(DateTime atUtc, string userId, string reasonProtected)
    {
        WithdrawnAtUtc = atUtc;
        WithdrawnByUserId = userId;
        WithdrawalReasonProtected = reasonProtected;
    }
    /// <summary>Belgenin okunan her şeyini siler. Geri alınamaz.</summary>
    public void Erase(DateTime atUtc)
    {
        ErasedAtUtc = atUtc;
        ExpiresOn = null;
        DescriptionProtected = null;
        FileNameProtected = string.Empty;
        WithdrawalReasonProtected = WithdrawalReasonProtected is null ? null : string.Empty;
    }
}
