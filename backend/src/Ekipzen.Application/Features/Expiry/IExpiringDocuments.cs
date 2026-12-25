namespace Ekipzen.Application.Features.Expiry;

/// <summary>
/// Bir firmanın süresi yaklaşan ve geçen belgeleri. Ekran ve e-posta aynı kuralı kullanır: geri çekilen, yenisi
/// yüklenmiş olan ve işten ayrılmış personele ait belge sayılmaz.
/// </summary>
public interface IExpiringDocuments
{
    /// <param name="until">Son tarihi en geç bu gün olanlar; geçmiştekiler de gelir.</param>
    Task<IReadOnlyList<ExpiringDocument>> ListAsync(DateOnly until, CancellationToken cancellationToken);

    /// <summary>Aynı belgeler, kişi ve belge bilgisi okunmadan.</summary>
    Task<IReadOnlyList<ExpiryDate>> ListDatesAsync(DateOnly until, CancellationToken cancellationToken);
}

public sealed record ExpiringDocument(
    int DocumentId, int EmployeeId, string EmployeeName, string TypeCode, DateOnly ExpiresOn)
{
    public override string ToString() => $"{nameof(ExpiringDocument)} {DocumentId}";
}

public sealed record ExpiryDate(int DocumentId, DateOnly ExpiresOn);
