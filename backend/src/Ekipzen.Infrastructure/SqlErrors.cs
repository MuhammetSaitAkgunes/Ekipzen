using Ekipzen.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure;

public static class SqlErrors
{
    private const int DuplicateKey = 2601;
    private const int Timeout = -2;
    private const int DeadlockVictim = 1205;
    private const byte ClientSeverity = 11;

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
    public static bool IsDeadlock(Exception exception) => NumberOf(exception) == DeadlockVictim;

    /// <summary>
    /// Bağlantının istemcisi, çalışan komutu yarıda bıraktı. Sunucunun kendi hatası bir numara taşır; bunda yalnız
    /// SqlClient'ın numarasız iletileri vardır.
    /// </summary>
    /// <remarks>İletiye bakılmaz: Windows'un dilinde gelir ("İşlem kullanıcı tarafından iptal edildi").</remarks>
    public static bool IsCanceledCommand(Exception exception) =>
        Find(exception) is { } sql && sql.Errors.Cast<SqlError>().All(error => error is { Number: 0, Class: ClientSeverity });

    /// <summary>İçerideki SQL hatasının numarası; SQL hatası yoksa <c>null</c>.</summary>
    public static int? NumberOf(Exception exception) => Find(exception)?.Number;

    private static SqlException? Find(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                return sql;
            }
        }

        return null;
    }
}
