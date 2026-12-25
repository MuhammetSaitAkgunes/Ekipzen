using System.Data;
using Ekipzen.Application.Common.Exceptions;
using Microsoft.Data.SqlClient;

namespace Ekipzen.Infrastructure;

/// <summary>
/// Aynı anda yalnız bir kez çalışabilecek işin kilidi. Platform veritabanındaki bağlantıya bağlıdır: uygulama
/// kapanırsa kendiliğinden kalkar, geride kilitli iş kalmaz.
/// </summary>
internal sealed class AppLock : IAsyncDisposable
{
    private readonly SqlConnection _connection;

    private AppLock(SqlConnection connection) => _connection = connection;

    /// <summary>Beklemez: kilit başkasındaysa <paramref name="busyMessage"/> ile çakışma döner.</summary>
    public static async Task<AppLock> AcquireAsync(
        string platformConnectionString, string resource, string busyMessage, CancellationToken cancellationToken)
    {
        // Havuza dönen bağlantı kilidi bırakmaz; havuzsuz bağlantı kapanınca kilit de kalkar.
        var connectionString = new SqlConnectionStringBuilder(platformConnectionString) { Pooling = false };
        var acquired = new AppLock(new SqlConnection(connectionString.ConnectionString));
        try
        {
            return await acquired.TryLockAsync(resource, cancellationToken)
                ? acquired
                : throw new ConflictException(busyMessage);
        }
        catch
        {
            await acquired.DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private async Task<bool> TryLockAsync(string resource, CancellationToken cancellationToken)
    {
        await _connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("sys.sp_getapplock", _connection)
        {
            CommandType = CommandType.StoredProcedure,
        };
        command.Parameters.AddWithValue("@Resource", resource);
        command.Parameters.AddWithValue("@LockMode", "Exclusive");
        command.Parameters.AddWithValue("@LockOwner", "Session");
        command.Parameters.AddWithValue("@LockTimeout", 0);
        var result = command.Parameters.Add("@Result", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        await command.ExecuteNonQueryAsync(cancellationToken);
        return (int)result.Value >= 0;
    }
}
