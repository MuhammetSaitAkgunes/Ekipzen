using Ekipzen.Infrastructure.Tenancy;

namespace Ekipzen.Infrastructure.Closing;

/// <summary>
/// Ayı kapatan işlem ile aya yazan işlemlerin kilidi. Yazanlar birbirini bekletmez, kapatan hepsini bekletir: ay ayrı
/// sorgularla okunurken arasına yazma giremez. Kilit firmanın veritabanındadır ve işlemle birlikte kalkar.
/// </summary>
/// <remarks>
/// İşlemin ilk kilidi budur, personelin satırı sonra kilitlenir. Ters sırada, satırı tutan bir işlem kapanışı, kapanış da
/// o satırı bekleyen başka bir işlemi bekler ve üçü birbirini kilitler.
/// </remarks>
internal static class MonthLock
{
    /// <summary>Aya yazan işlem; kapanış sürüyorsa bitmesini bekler.</summary>
    public static Task ShareMonthsAsync(this TenantDbContext db, CancellationToken cancellationToken) =>
        AcquireMonthsAsync(db, "Shared", cancellationToken);

    /// <summary>Ayı kapatan ya da açan işlem; süren yazmaların bitmesini bekler, yenilerini bekletir.</summary>
    public static Task HoldMonthsAsync(this TenantDbContext db, CancellationToken cancellationToken) =>
        AcquireMonthsAsync(db, "Exclusive", cancellationToken);

    private static async Task AcquireMonthsAsync(TenantDbContext db, string mode, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is { } current && db.MonthsLockedIn == current.TransactionId)
        {
            return;
        }

        var transaction = await db.AcquireAsync(
            "Ekipzen.Months", mode, "Şu anda bir ay kapatılıyor ya da açılıyor. Biraz sonra yeniden deneyin.", cancellationToken);
        db.MonthsLockedIn = transaction.TransactionId;
    }
}
