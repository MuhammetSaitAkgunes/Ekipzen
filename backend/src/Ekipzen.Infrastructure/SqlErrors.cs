using Ekipzen.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure;

public static class SqlErrors
{
    private const int DuplicateKey = 2601;
    private const int Timeout = -2;
    private const int DeadlockVictim = 1205;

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

    /// <summary>
    /// Birbirini kilitleyen iki işlemden sunucunun geri aldığı. Hiçbir şey yazılmamıştır; istek yinelenebilir.
    /// </summary>
    /// <remarks>EF Core kaydetme hatasını iki kat sarar, okuma hatasını bir kat; bu yüzden bütün iç hatalara bakılır.</remarks>
    public static bool IsDeadlock(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: DeadlockVictim })
            {
                return true;
            }
        }

        return false;
    }
}
