using Ekipzen.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure;

internal static class SqlErrors
{
    private const int DuplicateKey = 2601;
    private const int Timeout = -2;

    /// <summary>Benzersiz indekse takılan yazma: aynı anda gelen başka bir istek önce davrandı.</summary>
    public static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: DuplicateKey };

    /// <summary>
    /// Sunucu yazmayı kesin olarak reddetti. Kopan bağlantı ve süre aşımı buna girmez: onlarda kayıt yazılmış olabilir.
    /// </summary>
    public static bool IsRejected(DbUpdateException exception) =>
        exception.InnerException is SqlException sql
        && sql.Number != Timeout
        && !TenantDatabase.IsConnectionLoss(sql);
}
