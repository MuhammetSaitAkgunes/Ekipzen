using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ekipzen.Tests.Integration.Hosting;

public sealed class SaglikUcuTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task SaglikUcu_200Doner()
    {
        using var istemci = factory.CreateClient();

        var yanit = await istemci.GetAsync("/health");

        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
