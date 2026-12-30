using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Retention;

/// <summary>
/// Kalıcı olarak silinen belgenin satırı durur, ama hiçbir sorguya girmez: süzgeç tablonun kendisindedir, yeni yazılan sorgu
/// onu unutamaz. Silinenleri de görmesi gereken sorgu <see cref="WithErased{T}"/> ister.
/// </summary>
internal static class ErasedDocuments
{
    public const string Filter = "Erased";

    private static readonly string[] Lifted = [Filter];

    /// <summary>Firma süzgeci yerinde kalır.</summary>
    public static IQueryable<T> WithErased<T>(this IQueryable<T> rows)
        where T : class => rows.IgnoreQueryFilters(Lifted);
}
