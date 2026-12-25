namespace Ekipzen.Domain.Documents;

/// <summary>
/// Hangi belge ötekinin yenisidir. Yenilenen belge eskisinin yerine yazılmaz, yanına eklenir; eksik belge listesi de
/// süre bildirimi de eskisi için uyarmamak üzere buraya bakar.
/// </summary>
public static class DocumentRenewal
{
    /// <summary>
    /// Aynı türün süresi izlenecek belgesi: en ileri son tarihlisi. Ondan sonra yüklenmiş tarihsiz belge yenisi
    /// sayılır, çünkü tarih isteğe bağlıdır; o durumda <c>null</c> döner. Önceden yüklenmiş tarihsiz belge süresi
    /// dolanı örtmez.
    /// </summary>
    /// <param name="sameType">Bir personelin aynı türdeki, geri çekilmemiş belgeleri.</param>
    public static DocumentOnFile? Current(IEnumerable<DocumentOnFile> sameType)
    {
        var documents = sameType.ToList();
        var latest = documents.Where(d => d.ExpiresOn is not null).MaxBy(d => (d.ExpiresOn, d.Id));
        return latest is null || documents.Any(d => d.ExpiresOn is null && d.Id > latest.Id) ? null : latest;
    }

    /// <summary>
    /// Süresi izlenecek belgelerin hepsi. Karışık türde (<see cref="DocumentType.IsMixed"/>) belgeler birbirinin yenisi
    /// olmadığı için tarihi olan her belge, ötekilerde yalnız <see cref="Current"/>.
    /// </summary>
    /// <param name="typeCode">Belgelerin türü.</param>
    /// <param name="sameType">Bir personelin o türdeki, geri çekilmemiş belgeleri.</param>
    public static IEnumerable<DocumentOnFile> Watched(string typeCode, IEnumerable<DocumentOnFile> sameType)
    {
        if (DocumentCatalog.Find(typeCode) is { IsMixed: true })
        {
            return sameType.Where(d => d.ExpiresOn is not null);
        }

        return Current(sameType) is { } current ? [current] : [];
    }
}
