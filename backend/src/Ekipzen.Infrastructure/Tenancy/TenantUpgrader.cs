using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Nerede kalındığını ayrıca kaydetmez: her firmanın kendi veritabanı hangi migration'ları aldığını bilir.
/// Tabloları geride olan firma kapıda kapalıdır, bu yüzden taşıma sırasında kimse veri yazamaz.
/// </summary>
public sealed class TenantUpgrader(
    PlatformDbContext platform,
    TenantDatabase database,
    TenantConnectionStrings connections,
    ILogger<TenantUpgrader> logger) : ITenantUpgrader
{
    public async Task<UpgradeTenantsResult> UpgradeAllAsync(CancellationToken cancellationToken)
    {
        var tenants = await platform.Tenants.AsNoTracking().OrderBy(t => t.Id).ToListAsync(cancellationToken);

        var companies = new List<TenantUpgradeDto>(tenants.Count);
        foreach (var tenant in tenants)
        {
            // İstek bırakılırsa yeni firmaya başlanmaz, başlanmış olan yarıda kesilmez.
            cancellationToken.ThrowIfCancellationRequested();
            companies.Add(await UpgradeOneAsync(tenant));
        }

        return new UpgradeTenantsResult(companies.All(c => c.Outcome != TenantUpgradeOutcome.Failed), companies);
    }

    private async Task<TenantUpgradeDto> UpgradeOneAsync(Tenant tenant)
    {
        try
        {
            await using var provisioningLock = await ProvisioningLock.AcquireAsync(
                connections.Platform, tenant.DatabaseName, CancellationToken.None);

            // Listeden değil kilitten sonra okunur: öndeki firmalar taşınırken bu firma bakıma alınmış olabilir.
            var status = await platform.Tenants.Where(t => t.Id == tenant.Id).Select(t => t.Status).SingleAsync();
            if (status != TenantStatus.Active)
            {
                return Result(tenant, TenantUpgradeOutcome.Skipped, reason: $"Firma açık değil, durumu {status}.");
            }

            var applied = await database.UpgradeAsync(tenant, CancellationToken.None);
            if (applied.Count == 0)
            {
                return Result(tenant, TenantUpgradeOutcome.AlreadyCurrent);
            }

            logger.LogInformation(
                "Firmanın tabloları güncellendi. Firma={TenantId} Migration={Migrations}", tenant.Id, applied);
            return Result(tenant, TenantUpgradeOutcome.Upgraded, applied);
        }
        catch (TenantUpgradeException ex)
        {
            return Failure(tenant, ex.InnerException!, ex.Applied);
        }
        catch (Exception ex)
        {
            // Hangi hata olursa olsun: önceki firmaların sonucu kaybolmasın, sonrakiler de denensin.
            return Failure(tenant, ex, applied: []);
        }
    }

    private TenantUpgradeDto Failure(Tenant tenant, Exception exception, IReadOnlyList<string>? applied)
    {
        logger.LogError(
            exception,
            "Firmanın tabloları güncellenemedi, ötekilerle sürülüyor. Firma={TenantId} Uygulanan={Migrations}",
            tenant.Id,
            applied);
        var reason = ReasonFor(exception);
        return Result(
            tenant,
            TenantUpgradeOutcome.Failed,
            applied,
            applied is null ? $"{reason} Hangi migration'ların uygulandığı okunamadı." : reason);
    }

    /// <summary>SQL hatasının metni satırdaki değeri (ör. bir TC numarasını) taşıyabilir; yanıta yalnız numarası girer.</summary>
    private static string ReasonFor(Exception exception) => exception switch
    {
        ConflictException or TenantUnavailableException => exception.Message,
        SqlException sql => $"SQL hatası {sql.Number}. Ayrıntısı günlükte.",
        { InnerException: SqlException sql } => $"SQL hatası {sql.Number}. Ayrıntısı günlükte.",
        _ => $"Beklenmeyen hata: {exception.GetType().Name}. Ayrıntısı günlükte.",
    };

    private static TenantUpgradeDto Result(
        Tenant tenant, TenantUpgradeOutcome outcome, IReadOnlyList<string>? applied = null, string? reason = null) =>
        new(tenant.Id, tenant.Name, outcome, applied ?? [], reason);
}
