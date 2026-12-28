using System.Globalization;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Platform;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Yetkili firmaları dolaşan tek yol. Her firma kendi kapsamında ve yine erişim kapısından açılır: liste
/// okunurken kapatılan erişim ya da oturum, sırası gelen firmada geçersizdir.
/// </summary>
public sealed class AccessibleCompanies(
    TenantAccessGate gate,
    ICurrentUser user,
    IServiceScopeFactory scopes,
    ILogger<AccessibleCompanies> logger) : IAccessibleCompanies
{
    /// <summary>
    /// Sınır olmasaydı kilitli tek bir firma, SqlClient'ın varsayılan 30 saniyesi boyunca bütün listeyi
    /// bekletirdi. Uykudan yeni kalkan uygulamanın ilk bağlantısına yetecek kadar da uzundur.
    /// </summary>
    private static readonly TimeSpan LimitPerCompany = TimeSpan.FromSeconds(5);

    /// <summary>Platform veritabanının harmanlamasına bırakılmaz; sıra sunucuya göre değişirdi.</summary>
    private static readonly StringComparer TurkishOrder =
        StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);

    public async Task<IReadOnlyList<ListedCompany>> ListAsync(CancellationToken cancellationToken)
    {
        // Firmanın içinden bir şey okunmaz; seçilebilmesi yeter.
        static Task<int> Open(ICurrentTenant tenant, CancellationToken token) => Task.FromResult(tenant.Id);

        var readings = await ReadAsync<ICurrentTenant, int>(AccessArea.Company, Open, cancellationToken);
        var own = await ReadAsync<ICurrentTenant, int>(AccessArea.Self, Open, cancellationToken);
        return [.. InOrder(readings.Concat(own), r => r.Company).Select(r => new ListedCompany(r.Company, r.Available))];
    }

    public Task<IReadOnlyList<CompanyReading<TResult>>> ReadAsync<TService, TResult>(
        Func<TService, CancellationToken, Task<TResult>> read, CancellationToken cancellationToken)
        where TService : notnull => ReadAsync(AccessArea.Company, read, cancellationToken);

    private async Task<IReadOnlyList<CompanyReading<TResult>>> ReadAsync<TService, TResult>(
        AccessArea area, Func<TService, CancellationToken, Task<TResult>> read, CancellationToken cancellationToken)
        where TService : notnull
    {
        var session = user.RequiredSession;
        var companies = await gate.ListOpenAsync(session, area, cancellationToken);

        var readings = new List<CompanyReading<TResult>>(companies.Count);
        foreach (var company in InOrder(companies, c => c))
        {
            if (await ReadOneAsync(session, company, area, read, cancellationToken) is { } reading)
            {
                readings.Add(reading);
            }
        }

        return readings;
    }

    private static IEnumerable<T> InOrder<T>(IEnumerable<T> items, Func<T, AccessibleCompany> company) =>
        items.OrderBy(i => company(i).Name, TurkishOrder).ThenBy(i => company(i).Id).ThenBy(i => company(i).Role);

    /// <summary>Erişim, liste okunduktan sonra kapatılmışsa <c>null</c> döner.</summary>
    private async Task<CompanyReading<TResult>?> ReadOneAsync<TService, TResult>(
        UserSession session,
        AccessibleCompany company,
        AccessArea area,
        Func<TService, CancellationToken, Task<TResult>> read,
        CancellationToken cancellationToken)
        where TService : notnull
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(LimitPerCompany);

        await using var scope = scopes.CreateAsyncScope();
        var entered = false;
        try
        {
            if (!await TryEnterAsync(scope.ServiceProvider, session, company.Id, area, limit.Token))
            {
                return null;
            }

            entered = true;
            var service = scope.ServiceProvider.GetRequiredService<TService>();
            return new CompanyReading<TResult>(company, Available: true, await read(service, limit.Token));
        }
        catch (Exception ex) when (entered && TenantDatabase.IsSqlFailure(ex) && !limit.IsCancellationRequested)
        {
            // Bağlantı kopması da okuma kodundaki hatalı sorgu da olabilir; ikincisi uyarıların arasında kaybolmasın.
            logger.LogError(ex, "Firma okunurken SQL hatası, ötekilerle sürülüyor. Firma={TenantId}", company.Id);
            return new CompanyReading<TResult>(company, Available: false, default);
        }
        catch (Exception ex) when (IsUnavailable(ex, limit.IsCancellationRequested)
            && !cancellationToken.IsCancellationRequested)
        {
            // Yanıt yalnız "okunamadı" der; neden başka hiçbir yerde kalmaz.
            logger.LogWarning(ex, "Firma okunamadı, ötekilerle sürülüyor. Firma={TenantId}", company.Id);
            return new CompanyReading<TResult>(company, Available: false, default);
        }
    }

    private static async Task<bool> TryEnterAsync(
        IServiceProvider services, UserSession session, int tenantId, AccessArea area, CancellationToken cancellationToken)
    {
        try
        {
            await services.GetRequiredService<TenantAccessGate>().EnterAsync(session, tenantId, area, cancellationToken);
            return true;
        }
        catch (NotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// Kapı, firmanın kendi SQL hatasını <see cref="TenantUnavailableException"/> olarak verir. Süre dolmadan
    /// ham gelen SQL hatası platform veritabanınındır: firmalar kapalı görünmesin, istek 500 dönsün.
    /// </summary>
    private static bool IsUnavailable(Exception exception, bool timedOut) =>
        exception is TenantUnavailableException or OperationCanceledException
        || (timedOut && TenantDatabase.IsSqlFailure(exception));
}
