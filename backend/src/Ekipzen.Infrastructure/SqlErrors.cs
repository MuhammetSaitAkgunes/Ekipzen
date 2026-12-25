using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure;

internal static class SqlErrors
{
    private const int DuplicateKey = 2601;

    /// <summary>Benzersiz indekse takılan yazma: aynı anda gelen başka bir istek önce davrandı.</summary>
    public static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: DuplicateKey };
}
