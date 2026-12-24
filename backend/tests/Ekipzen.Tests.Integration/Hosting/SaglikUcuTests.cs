using System.Net;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;

namespace Ekipzen.Tests.Integration.Hosting;

public sealed class SaglikUcuTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    [Fact]
    public async Task SaglikUcu_PlatformVeritabaniAcikken_200Doner()
    {
        using var istemci = fikstur.Uygulama.CreateClient();

        var yanit = await istemci.GetAsync("/health");

        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SaglikUcu_PlatformVeritabaniYokken_503Doner()
    {
        await using var uygulama = fikstur.YeniUygulama(ayarlar =>
            ayarlar["ConnectionStrings:PlatformConnection"] += ";Database=OlmayanVeritabani");
        using var istemci = uygulama.CreateClient();

        var yanit = await istemci.GetAsync("/health");

        yanit.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
}
