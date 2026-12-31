using System.Data;
using Ekipzen.Application.Common.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>Bir satıra değil bir işe ait kilit. Firmanın veritabanındadır ve işlemle birlikte kalkar.</summary>
internal static class NamedLock
{
    private const int TimeoutMilliseconds = 15_000;

    /// <param name="db">İşlemi açılmış bağlam.</param>
    /// <param name="resource">Kilidin adı.</param>
    /// <param name="mode"><c>Shared</c> ya da <c>Exclusive</c>.</param>
    /// <param name="busy">Beklemekle kilit boşalmadıysa kişiye söylenen.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <returns>Kilidi tutan işlem.</returns>
    /// <exception cref="ConflictException">Kilit boşalmadı.</exception>
    public static async Task<IDbContextTransaction> AcquireAsync(
        this TenantDbContext db, string resource, string mode, string busy, CancellationToken cancellationToken)
    {
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Kilit yalnız bir işlemin içinde alınır.");
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = @mode, @LockOwner = N'Transaction', @LockTimeout = @timeout",
            [result, new SqlParameter("@resource", resource), new SqlParameter("@mode", mode), new SqlParameter("@timeout", TimeoutMilliseconds)],
            cancellationToken);
        return (int)result.Value < 0 ? throw new ConflictException(busy) : transaction;
    }
}
