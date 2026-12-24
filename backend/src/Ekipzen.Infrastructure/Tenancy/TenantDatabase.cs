using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Domain.Platform;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Firma veritabanının sahibi ve şeması. Sahip damgası tabloda değil veritabanının kendi
/// özelliğinde (extended property) durur: tablolar kurulmadan önce, tek adımda yazılabilir.
/// Kurulum bundan sonra kesilirse veritabanının kime ait olduğu bellidir.
/// </summary>
public sealed class TenantDatabase(TenantConnectionStrings connections, IServiceScopeFactory scopes)
{
    private const string Collation = "Turkish_CI_AS";
    private const string StampProperty = "Ekipzen.DatabaseStamp";

    /// <summary>SQL Server, veritabanı yokken de kullanıcının yetkisi yokken de bu numarayı döner.</summary>
    private const int CannotOpenDatabase = 4060;

    /// <summary>SQL Server bu ağırlıktan başlayarak hatayla birlikte bağlantıyı da keser.</summary>
    private const byte ConnectionEndingSeverity = 20;

    /// <summary>
    /// Dolu bir tabloyu değiştirmek SqlClient'ın varsayılan 30 saniyesini aşabilir; süre dolunca geri
    /// alınan taşıma, yeniden denendiğinde de aynı yerde kalırdı.
    /// </summary>
    private static readonly TimeSpan MigrationCommandTimeout = TimeSpan.FromMinutes(5);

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
        await using var scope = OpenScope(connections.For(tenant.DatabaseName), tenant);
        var db = scope.ServiceProvider.GetRequiredService<TenantDbContext>();
        if (await ReadStampAsync(db, cancellationToken) is null)
        {
            await db.Database.ExecuteSqlAsync(
                $"EXEC sys.sp_addextendedproperty @name = {StampProperty}, @value = {StampOf(tenant)}",
                cancellationToken);
        }

        await db.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>
    /// Kurulu firmanın tablolarını bu sürüme taşır ve uygulanan migration'ları döner; eksik yoksa boş liste.
    /// Damgası tutmayan veritabanına hiçbir şey yazmaz. Yarıda kalırsa yeniden çağrılınca kalanı uygular.
    /// </summary>
    /// <exception cref="TenantUpgradeException">Bir migration hata verdi; öncekiler uygulanmış olabilir.</exception>
    public async Task<IReadOnlyList<string>> UpgradeAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        await using var scope = OpenScope(connections.ForSingleUse(tenant.DatabaseName), tenant);
        var db = scope.ServiceProvider.GetRequiredService<TenantDbContext>();

        // Bağlantı baştan sona aynıdır, koparsa yenilenmez: tabloları değişen veritabanı, damgası okunanın
        // ta kendisidir.
        await db.Database.OpenConnectionAsync(cancellationToken);
        var pending = await ReadPendingMigrationsAsync(tenant, db, cancellationToken);
        if (pending.Count == 0)
        {
            return pending;
        }

        try
        {
            db.Database.SetCommandTimeout(MigrationCommandTimeout);
            await db.Database.MigrateAsync(cancellationToken);
            return pending;
        }
        catch (Exception ex)
        {
            throw new TenantUpgradeException(await TryReadAppliedAsync(tenant, pending, cancellationToken), ex);
        }
    }

    /// <summary>Çalışan firmanın veritabanı gerçekten onun mu ve tabloları bu sürüme uygun mu?</summary>
    public async Task EnsureReadyAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        await using var scope = OpenScope(connections.For(tenant.DatabaseName), tenant);
        await using var db = QuietContext(scope.ServiceProvider);
        try
        {
            if ((await ReadPendingMigrationsAsync(tenant, db, cancellationToken)).Count > 0)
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

    private static async Task<IReadOnlyList<string>> ReadPendingMigrationsAsync(
        Tenant tenant, TenantDbContext db, CancellationToken cancellationToken)
    {
        if (await ReadStampAsync(db, cancellationToken) != StampOf(tenant))
        {
            throw new TenantUnavailableException(tenant.Id, "veritabanının damgası bu firmanın değil");
        }

        return [.. await db.Database.GetPendingMigrationsAsync(cancellationToken)];
    }

    /// <summary>Hata bağlantıyı da kesmiş olabilir, bu yüzden yeni bir bağlantıyla sorar.</summary>
    private async Task<IReadOnlyList<string>?> TryReadAppliedAsync(
        Tenant tenant, IReadOnlyList<string> pendingBefore, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = OpenScope(connections.ForSingleUse(tenant.DatabaseName), tenant);
            var db = scope.ServiceProvider.GetRequiredService<TenantDbContext>();
            return [.. pendingBefore.Except(await ReadPendingMigrationsAsync(tenant, db, cancellationToken))];
        }
        catch (Exception ex) when (IsSqlFailure(ex) || ex is TenantUnavailableException)
        {
            // Asıl hata taşımanınkidir; bu okuma onu örtmesin.
            return null;
        }
    }

    /// <summary>Denetimsiz bağlanır; bağlamın ayarları, isteklerin kullandığıyla aynıdır.</summary>
    private AsyncServiceScope OpenScope(string connectionString, Tenant tenant)
    {
        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentTenant>().Select(tenant.Id, connectionString);
        return scope;
    }

    /// <summary>
    /// EF'in günlüğüne yazmayan bağlam. Yoklama her istekte çalışır; açılamayan firmayı zaten onu açmaya
    /// çalışan kod, firma numarasıyla ve kendi seçtiği düzeyde yazar.
    /// </summary>
    private static TenantDbContext QuietContext(IServiceProvider services)
    {
        var options = new DbContextOptionsBuilder<TenantDbContext>(
            services.GetRequiredService<DbContextOptions<TenantDbContext>>());
        options.UseLoggerFactory(NullLoggerFactory.Instance);
        return new TenantDbContext(options.Options, services.GetRequiredService<CurrentTenant>());
    }

    private async Task<DatabaseState?> ReadStateAsync(string databaseName, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connections.ForSingleUse(databaseName));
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
