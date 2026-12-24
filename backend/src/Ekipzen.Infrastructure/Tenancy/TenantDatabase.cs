using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Domain.Platform;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Firma veritabanının sahibi ve şeması. Sahip damgası tabloda değil veritabanının kendi
/// özelliğinde (extended property) durur: tablolar kurulmadan önce, tek adımda yazılabilir.
/// Kurulum bundan sonra kesilirse veritabanının kime ait olduğu bellidir.
/// </summary>
public sealed class TenantDatabase(TenantConnectionStrings connections)
{
    private const string Collation = "Turkish_CI_AS";
    private const string StampProperty = "Ekipzen.DatabaseStamp";

    /// <summary>SQL Server, veritabanı yokken de kullanıcının yetkisi yokken de bu numarayı döner.</summary>
    private const int CannotOpenDatabase = 4060;

    /// <summary>SQL Server bu ağırlıktan başlayarak hatayla birlikte bağlantıyı da keser.</summary>
    private const byte ConnectionEndingSeverity = 20;

    /// <summary>
    /// Kurulumun bu veritabanında başlayabileceğini ya da sürebileceğini doğrular, hiçbir şey yazmaz.
    /// </summary>
    public async Task EnsureUsableAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        var state = await ReadStateAsync(tenant.DatabaseName, cancellationToken)
            ?? throw Rejected("Veritabanı açılamadı: yok ya da uygulamanın SQL kullanıcısına yetki verilmemiş.");

        // Yetkisi eksik kullanıcı göremediği nesneyi yok sayar; dolu veritabanı boş görünürdü.
        if (!state.HasControl)
        {
            throw Rejected("Uygulamanın SQL kullanıcısı bu veritabanında db_owner olmalı.");
        }

        if (state.Stamp is null ? state.ObjectCount > 0 : state.Stamp != StampOf(tenant))
        {
            throw Rejected(state.Stamp is null
                ? "Veritabanı boş değil. Panelden yeni ve boş bir veritabanı açın."
                : "Veritabanı başka bir firmaya ait. Panelden yeni ve boş bir veritabanı açın.");
        }

        if (state.Collation != Collation)
        {
            throw Rejected($"Veritabanının harmanlaması {Collation} olmalı, şu an {state.Collation}.");
        }
    }

    /// <summary>Damgayı ve eksik tabloları yazar. Tekrar çağrılabilir.</summary>
    public async Task InstallAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        await using var db = Open(tenant);
        if (await ReadStampAsync(db, cancellationToken) is null)
        {
            await db.Database.ExecuteSqlAsync(
                $"EXEC sys.sp_addextendedproperty @name = {StampProperty}, @value = {StampOf(tenant)}",
                cancellationToken);
        }

        await db.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>Çalışan firmanın veritabanı gerçekten onun mu ve tabloları bu sürüme uygun mu?</summary>
    public async Task EnsureReadyAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        await using var db = Open(tenant);
        try
        {
            if (await ReadStampAsync(db, cancellationToken) != StampOf(tenant))
            {
                throw new TenantUnavailableException(tenant.Id, "veritabanının damgası bu firmanın değil");
            }

            if ((await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
            {
                throw new TenantUnavailableException(tenant.Id, "veritabanının şeması bu sürümün gerisinde");
            }
        }
        catch (Exception ex) when (IsSqlFailure(ex) && !cancellationToken.IsCancellationRequested)
        {
            throw new TenantUnavailableException(tenant.Id, "veritabanı yanıt vermiyor", ex);
        }
    }

    /// <remarks>EF, geçici saydığı SQL hatasını (kapalı veritabanı da öyledir) başka bir istisnaya sarar.</remarks>
    internal static bool IsSqlFailure(Exception exception) =>
        exception is SqlException or InvalidOperationException { InnerException: SqlException };

    /// <summary>
    /// Bağlantı koptu ya da hiç kurulamadı. Hatalı sorgu ve süre aşımı buna girmez; onlar koddaki bir
    /// sorundur ve firma kapalıymış gibi görünmemeli.
    /// </summary>
    public static bool IsConnectionLoss(Exception exception)
    {
        // Asıl hata içeride olabilir: EF kendi istisnasına, SqlClient de "yeniden bağlanılamadı"ya sarar.
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql
                && (sql.Class >= ConnectionEndingSeverity || sql.Number == CannotOpenDatabase))
            {
                return true;
            }
        }

        return false;
    }

    private static string StampOf(Tenant tenant) => tenant.DatabaseStamp.ToString("D");

    private static ValidationException Rejected(string message) =>
        new([new ValidationFailure(nameof(ProvisionTenantCommand.DatabaseName), message)]);

    private static async Task<string?> ReadStampAsync(TenantDbContext db, CancellationToken cancellationToken) =>
        (await db.Database.SqlQuery<string>(
            $"SELECT CONVERT(nvarchar(36), value) AS Value FROM sys.extended_properties WHERE class = 0 AND name = {StampProperty}")
            .ToListAsync(cancellationToken)).SingleOrDefault();

    private TenantDbContext Open(Tenant tenant)
    {
        var connectionString = connections.For(tenant.DatabaseName);
        var current = new CurrentTenant();
        current.Select(tenant.Id, connectionString);

        var options = new DbContextOptionsBuilder<TenantDbContext>();
        options.UseTenantDatabase(connectionString);
        return new TenantDbContext(options.Options, current);
    }

    private async Task<DatabaseState?> ReadStateAsync(string databaseName, CancellationToken cancellationToken)
    {
        // Havuz, açılamayan bağlantının hatasını bir süre saklar; yetkiyi verip hemen yeniden
        // deneyen operatör eski hatayı görürdü.
        var connectionString = new SqlConnectionStringBuilder(connections.For(databaseName)) { Pooling = false };
        await using var connection = new SqlConnection(connectionString.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == CannotOpenDatabase)
        {
            return null;
        }

        await using var command = new SqlCommand(
            """
            SELECT
                CONVERT(nvarchar(128), DATABASEPROPERTYEX(DB_NAME(), 'Collation')),
                CONVERT(bit, HAS_PERMS_BY_NAME(QUOTENAME(DB_NAME()), 'DATABASE', 'CONTROL')),
                (SELECT COUNT(*) FROM sys.objects WHERE is_ms_shipped = 0),
                (SELECT CONVERT(nvarchar(36), value) FROM sys.extended_properties WHERE class = 0 AND name = @stamp)
            """,
            connection);
        command.Parameters.AddWithValue("@stamp", StampProperty);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return new DatabaseState(
            reader.GetString(0), reader.GetBoolean(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : reader.GetString(3));
    }

    private sealed record DatabaseState(string Collation, bool HasControl, int ObjectCount, string? Stamp);
}
