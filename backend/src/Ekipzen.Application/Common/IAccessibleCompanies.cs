using Ekipzen.Domain.Platform;

namespace Ekipzen.Application.Common;

/// <summary>
/// İsteği yapan kişinin girebildiği bütün firmalar. Birden çok firmayı okuyan her ekran bunu kullanır;
/// hangi firmaların okunacağı istekten değil, açık erişim kayıtlarından gelir.
/// </summary>
public interface IAccessibleCompanies
{
    /// <summary>
    /// Kişinin yetkilisi ya da müşaviri olduğu firmalar ve çalışanı olduğu firmalar. Yalnız firmanın açılıp açılmadığına
    /// bakar, içinden bir şey okumaz. İkisi birden olan firma iki kez gelir, roller ayrıdır.
    /// </summary>
    Task<IReadOnlyList<ListedCompany>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// <paramref name="read"/> işlemini kişinin yetkilisi ya da müşaviri olduğu her firma için, o firmanın veritabanına bağlı
    /// <typeparamref name="TService"/> ile sırayla çalıştırır. Açılamayan, okunamayan ya da süresinde yanıt
    /// vermeyen firma ötekileri düşürmez, <see cref="CompanyReading{TResult}.Available"/> <c>false</c> döner.
    /// Sonuç firma adına göre sıralıdır. Kişinin yalnız çalışanı olduğu firma okunmaz.
    /// </summary>
    /// <remarks>
    /// Bağlantı okumadan hemen sonra kapanır: <paramref name="read"/> sorgu değil, belleğe alınmış sonuç dönmeli.
    /// Okurken alınan SQL hatası da o firmayı okunamadı sayar, sorgu hatalı olsa bile; <c>Error</c> olarak günlüğe düşer.
    /// Firma başına süre ona verilen iptal işaretiyle uygulanır; sorgulara o geçirilmeli.
    /// </remarks>
    Task<IReadOnlyList<CompanyReading<TResult>>> ReadAsync<TService, TResult>(
        Func<TService, CancellationToken, Task<TResult>> read, CancellationToken cancellationToken)
        where TService : notnull;
}

/// <summary>Kişinin girebildiği firma ve oradaki rolü.</summary>
public sealed record AccessibleCompany
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required AccessRole Role { get; init; }
}

/// <param name="Available">Firma şu an açılamıyorsa <c>false</c>. Neden yalnız günlüktedir.</param>
public sealed record ListedCompany(AccessibleCompany Company, bool Available);

/// <param name="Company">Okunan firma.</param>
/// <param name="Available">Firma şu an okunamıyorsa <c>false</c>. Neden yalnız günlüktedir.</param>
/// <param name="Result">Yalnız <paramref name="Available"/> <c>true</c> ise anlamlıdır.</param>
public sealed record CompanyReading<TResult>(AccessibleCompany Company, bool Available, TResult? Result);
