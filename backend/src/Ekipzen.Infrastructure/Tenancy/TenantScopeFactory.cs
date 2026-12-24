using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// İstek dışında ya da birden çok firmayla çalışırken firma başına ayrı kapsam açar. Firma, kapsam
/// dönmeden seçilir; içinden çözülen her servis doğru veritabanına bağlanır.
/// Kişinin yetkisine bakmaz; istek işleyen kod kullanamaz (mimari test).
/// </summary>
public sealed class TenantScopeFactory(IServiceScopeFactory scopes)
{
    public async Task<AsyncServiceScope> OpenAsync(int tenantId, CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<TenantSelector>().SelectAsync(tenantId, cancellationToken);
            return scope;
        }
        catch
        {
            await scope.DisposeAsync();
            throw;
        }
    }
}
