using Ekipzen.Infrastructure.Notifications;
using Ekipzen.Infrastructure.Tenancy;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Bir istek firmaya yalnız erişim kapısından bağlanır. Aşağıdaki tipler kapsamı kişinin yetkisine
/// bakmadan bir firmaya bağlayabilir; listeye yeni bir kullanan eklemek bilinçli bir karar olmalı.
/// </summary>
public sealed class FirmayiYalnizKapiSecerTests
{
    private const string Kayit = nameof(Infrastructure.DependencyInjection);

    [Theory]
    [InlineData(typeof(TenantSelector), Kayit, nameof(TenantAccessGate), nameof(TenantScopeFactory))]
    // Kendiliğinden giden hatırlatma kişinin isteği değildir: operatörün isteğiyle bütün firmalara bakar, okuduğunu yalnız o firmanın
    // yetkilisine ve müşavirine yazar.
    [InlineData(typeof(TenantScopeFactory), Kayit, nameof(AutomaticReminderSender))]
    [InlineData(typeof(TenantAccessGate), Kayit, "TenantAccessMiddleware", nameof(AccessibleCompanies))]
    [InlineData(typeof(CurrentAccess), Kayit, nameof(TenantAccessGate))]
    [InlineData(typeof(CurrentTenant), Kayit, nameof(TenantSelector), nameof(TenantDatabase), nameof(TenantDbContextFactory))]
    [InlineData(typeof(TenantConnectionStrings), Kayit, nameof(TenantSelector), nameof(TenantDatabase), nameof(TenantProvisioner), nameof(TenantUpgrader))]
    [InlineData(typeof(TenantDatabaseOptions), Kayit, nameof(TenantDbContextFactory))]
    public void YalnizBunlarKullanir(Type tip, params string[] kullananlar) =>
        TipBasvurulari.Kullanan(tip).Should().BeEquivalentTo(kullananlar);
}
