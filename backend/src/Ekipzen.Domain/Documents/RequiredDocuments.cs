namespace Ekipzen.Domain.Documents;

/// <summary>
/// Bir personelin dosyasında bulunması gereken ama olmayan ya da süresi dolmuş belgeler. Elle tutulan bir eksik
/// kaydı yoktur: sonuç her seferinde <see cref="DocumentCatalog"/> ile arşivdeki belgelerden çıkar.
/// </summary>
public static class RequiredDocuments
{
    /// <summary>Yokluğu eksik sayılabilen türler, katalogdaki sırasıyla.</summary>
    public static IReadOnlyList<DocumentType> Types { get; } =
        [.. DocumentCatalog.Categories.SelectMany(c => c.Types).Where(t => t.Requirement != DocumentRequirement.Optional)];

    /// <param name="hasLeft">İşten ayrılanın belgesi yenilenemez; süresi dolmuş olması uyarı sayılmaz.</param>
    /// <param name="documents">Personelin geri çekilmemiş belgeleri.</param>
    /// <param name="today">Son tarihi bugün olan belge hâlâ geçerlidir.</param>
    public static DocumentGaps Check(bool hasLeft, IEnumerable<DocumentOnFile> documents, DateOnly today)
    {
        var byType = documents.ToLookup(d => d.TypeCode, StringComparer.Ordinal);
        var missing = new List<string>();
        var expired = new List<ExpiredDocument>();
        foreach (var type in Types.Where(t => t.Requirement == DocumentRequirement.Always || hasLeft))
        {
            if (!byType.Contains(type.Code))
            {
                missing.Add(type.Code);
            }
            else if (!hasLeft && DocumentRenewal.Current(byType[type.Code])?.ExpiresOn is { } expiry && expiry < today)
            {
                expired.Add(new ExpiredDocument(type.Code, expiry));
            }
        }

        return new DocumentGaps(missing, expired);
    }
}

/// <param name="Id">Büyük olan sonra yüklenmiştir.</param>
public sealed record DocumentOnFile(int Id, string TypeCode, DateOnly? ExpiresOn);

/// <param name="Missing">Dosyada hiç bulunmayan zorunlu türlerin kodları.</param>
/// <param name="Expired">Dosyada bulunan, ama en yenisinin de süresi dolmuş zorunlu belgeler.</param>
public sealed record DocumentGaps(IReadOnlyList<string> Missing, IReadOnlyList<ExpiredDocument> Expired)
{
    public bool Any => Missing.Count + Expired.Count > 0;
}

public sealed record ExpiredDocument(string Type, DateOnly ExpiresOn);
