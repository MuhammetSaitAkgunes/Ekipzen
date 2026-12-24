using System.Net.Http.Json;
using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>Uygulama, platform veritabanı ve testin panelden açılmış saydığı firma veritabanları.</summary>
public sealed class FirmaFiksturu : IAsyncLifetime
{
    public const string FirmaAdi = "Deneme Ltd. Şti.";

    private readonly List<string> _veritabanlari = [];

    public KimlikFiksturu Kimlik { get; } = new();

    public Task InitializeAsync() => Kimlik.InitializeAsync();

    public async Task DisposeAsync()
    {
        await Task.WhenAll(_veritabanlari.Select(TestSunucusu.SilAsync));
        await Kimlik.DisposeAsync();
    }

    public static string YeniVeritabaniAdi() => $"EkipzenFirmaTest_{Guid.NewGuid():N}";

    public async Task<string> BosVeritabaniAsync(string harmanlama = "Turkish_CI_AS")
    {
        var ad = YeniVeritabaniAdi();
        await TestSunucusu.AcAsync(ad, harmanlama);
        _veritabanlari.Add(ad);
        return ad;
    }

    public async Task<HttpResponseMessage> KurAsync(
        string veritabani,
        string firmaAdi = FirmaAdi,
        string? eposta = null,
        string? anahtar = KimlikFiksturu.OperatorAnahtari,
        WebApplicationFactory<Program>? uygulama = null)
    {
        using var istemci = (uygulama ?? Kimlik.Uygulama).CreateClient();
        if (anahtar is not null)
        {
            istemci.DefaultRequestHeaders.Add("X-Operator-Key", anahtar);
        }

        return await istemci.PostAsJsonAsync("/api/operator/firmalar", new
        {
            companyName = firmaAdi,
            databaseName = veritabani,
            adminName = "Ayşe Yılmaz",
            adminEmail = eposta ?? KimlikFiksturu.YeniEposta(),
        });
    }

    /// <summary>Yeni bir boş veritabanına kurulmuş, çalışan firma.</summary>
    public async Task<Tenant> KuruluFirmaAsync()
    {
        var veritabani = await BosVeritabaniAsync();
        await OkuAsync(await KurAsync(veritabani));
        return (await KayitAsync(veritabani))!;
    }

    public async Task<Tenant?> KayitAsync(string veritabani)
    {
        await using var platform = Kimlik.Veritabani.YeniBaglam();
        return await platform.Tenants.SingleOrDefaultAsync(t => t.DatabaseName == veritabani);
    }

    public Task DurumYazAsync(int firma, TenantStatus durum) => TestSunucusu.CalistirAsync(
        Kimlik.Veritabani.Ad, $"UPDATE Tenants SET Status = N'{durum}' WHERE Id = {firma}");

    public static async Task<ProvisionTenantResult> OkuAsync(HttpResponseMessage yanit)
    {
        yanit.IsSuccessStatusCode.Should().BeTrue(await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<ProvisionTenantResult>())!;
    }
}
