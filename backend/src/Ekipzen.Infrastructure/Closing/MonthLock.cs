using System.Data;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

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
    private const int TimeoutMilliseconds = 15_000;

    /// <summary>Aya yazan işlem; kapanış sürüyorsa bitmesini bekler.</summary>
    public static Task ShareMonthsAsync(this TenantDbContext db, CancellationToken cancellationToken) =>
        AcquireAsync(db, "Shared", cancellationToken);

    /// <summary>Ayı kapatan ya da açan işlem; süren yazmaların bitmesini bekler, yenilerini bekletir.</summary>
    public static Task HoldMonthsAsync(this TenantDbContext db, CancellationToken cancellationToken) =>
        AcquireAsync(db, "Exclusive", cancellationToken);

    private static async Task AcquireAsync(TenantDbContext db, string mode, CancellationToken cancellationToken)
    {
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Ay kilidi yalnız bir işlemin içinde alınır.");
        if (db.MonthsLockedIn == transaction.TransactionId)
        {
            return;
        }

        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = N'Ekipzen.Months', @LockMode = @mode, @LockOwner = N'Transaction', @LockTimeout = @timeout",
            [result, new SqlParameter("@mode", mode), new SqlParameter("@timeout", TimeoutMilliseconds)],
            cancellationToken);
        if ((int)result.Value < 0)
        {
            throw new ConflictException("Şu anda bir ay kapatılıyor ya da açılıyor. Biraz sonra yeniden deneyin.");
        }

        db.MonthsLockedIn = transaction.TransactionId;
    }
}
