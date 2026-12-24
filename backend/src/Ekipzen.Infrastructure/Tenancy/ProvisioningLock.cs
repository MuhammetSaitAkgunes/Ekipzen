using System.Data;
using Ekipzen.Application.Common.Exceptions;
using Microsoft.Data.SqlClient;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Aynı veritabanında kurulum ve tablo güncellemesi birbirinin arasına giremez. Kilit platform veritabanındaki
/// bağlantıya bağlıdır: uygulama kapanırsa kendiliğinden kalkar, geride kilitli veritabanı kalmaz.
/// </summary>
internal sealed class ProvisioningLock : IAsyncDisposable
{
    private readonly SqlConnection _connection;

    private ProvisioningLock(SqlConnection connection) => _connection = connection;

    public static async Task<ProvisioningLock> AcquireAsync(
        string platformConnectionString, string databaseName, CancellationToken cancellationToken)
    {
        // Havuza dönen bağlantı kilidi bırakmaz; havuzsuz bağlantı kapanınca kilit de kalkar.
        var connectionString = new SqlConnectionStringBuilder(platformConnectionString) { Pooling = false };
        var acquired = new ProvisioningLock(new SqlConnection(connectionString.ConnectionString));
        try
        {
            await acquired.LockAsync(databaseName, cancellationToken);
            return acquired;
        }
        catch
        {
            await acquired.DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private async Task LockAsync(string databaseName, CancellationToken cancellationToken)
    {
        await _connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("sys.sp_getapplock", _connection)
        {
            CommandType = CommandType.StoredProcedure,
        };

        // Veritabanı adında büyük küçük harf ayrılmaz, kilit adında ayrılır.
        command.Parameters.AddWithValue("@Resource", $"Ekipzen.Provisioning:{databaseName.ToUpperInvariant()}");
        command.Parameters.AddWithValue("@LockMode", "Exclusive");
        command.Parameters.AddWithValue("@LockOwner", "Session");
        command.Parameters.AddWithValue("@LockTimeout", 0);
        var result = command.Parameters.Add("@Result", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        await command.ExecuteNonQueryAsync(cancellationToken);

        if ((int)result.Value < 0)
        {
            throw new ConflictException("Bu veritabanında bir kurulum ya da güncelleme şu an sürüyor.");
        }
    }
}
