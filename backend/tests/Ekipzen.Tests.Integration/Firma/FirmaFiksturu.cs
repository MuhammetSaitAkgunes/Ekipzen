using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>Uygulama, platform veritabanı ve testin panelden açılmış saydığı firma veritabanları.</summary>
public sealed class FirmaFiksturu : IAsyncLifetime
{
    public const string FirmaAdi = "Deneme Ltd. Şti.";
    public const string OnayVeren = "Fatma Demir";

    /// <summary>API'nin yazdığı biçim: roller adıyla gider, sayıyla değil.</summary>
    public static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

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

    public Task<HttpResponseMessage> KurAsync(
        string veritabani,
        string firmaAdi = FirmaAdi,
        string? eposta = null,
        string? anahtar = KimlikFiksturu.OperatorAnahtari,
        WebApplicationFactory<Program>? uygulama = null) =>
        OperatorAsync("/api/operator/firmalar", new
        {
            companyName = firmaAdi,
            databaseName = veritabani,
            adminName = "Ayşe Yılmaz",
            adminEmail = eposta ?? KimlikFiksturu.YeniEposta(),
        }, anahtar, uygulama);

    public async Task<HttpResponseMessage> OperatorAsync(
        string adres,
        object govde,
        string? anahtar = KimlikFiksturu.OperatorAnahtari,
        WebApplicationFactory<Program>? uygulama = null)
    {
        using var istemci = (uygulama ?? Kimlik.Uygulama).CreateClient();
        if (anahtar is not null)
        {
            istemci.DefaultRequestHeaders.Add("X-Operator-Key", anahtar);
        }

        return await istemci.PostAsJsonAsync(adres, govde);
    }

    public Task<HttpResponseMessage> ErisimAcAsync(
        int firma,
        string eposta,
        object? rol,
        string? onayVeren = null,
        string? onayTarihi = null,
        WebApplicationFactory<Program>? uygulama = null) =>
        OperatorAsync($"/api/operator/firmalar/{firma}/erisimler", new
        {
            name = "Mehmet Kaya",
            email = eposta,
            role = rol,
            consentGivenBy = onayVeren,
            consentDate = onayTarihi,
        }, uygulama: uygulama);

    public Task<HttpResponseMessage> MusavirIsteAsync(
        int firma, string eposta, WebApplicationFactory<Program>? uygulama = null) =>
        ErisimAcAsync(firma, eposta, "Advisor", OnayVeren, "2026-12-24", uygulama);

    public async Task MusavirYapAsync(int firma, string eposta)
    {
        var yanit = await MusavirIsteAsync(firma, eposta);
        yanit.IsSuccessStatusCode.Should().BeTrue(await yanit.Content.ReadAsStringAsync());
    }

    public Task<HttpResponseMessage> KapatAsync(int firma, string eposta) =>
        OperatorAsync($"/api/operator/firmalar/{firma}/erisimler/kapat", new { email = eposta });

    /// <summary>Yeni bir boş veritabanına kurulmuş, çalışan firma.</summary>
    public async Task<Tenant> KuruluFirmaAsync(string firmaAdi = FirmaAdi, string? eposta = null)
    {
        var veritabani = await BosVeritabaniAsync();
        await OkuAsync(await KurAsync(veritabani, firmaAdi, eposta));
        return (await KayitAsync(veritabani))!;
    }

    /// <summary>İçinde <see cref="DenemeKaydi"/> tablosu da olan, çalışan firma.</summary>
    public async Task<Tenant> TabloluFirmaAsync(string? eposta = null)
    {
        var firma = await KuruluFirmaAsync(eposta: eposta);
        await TestSunucusu.CalistirAsync(firma.DatabaseName, DenemeKaydi.TabloAc);
        return firma;
    }

    /// <summary><see cref="DenemeKaydi"/> tablosunu ve <see cref="DenemeController"/> uçlarını tanıyan uygulama.</summary>
    public WebApplicationFactory<Program> DenemeUygulamasi(
        Action<IServiceCollection>? servisler = null) => Kimlik.YeniUygulama(servisler: s =>
    {
        s.ConfigureDbContext<TenantDbContext>(o => o.ReplaceService<IModelCustomizer, DenemeTablosuEkleyen>());
        s.AddControllers().AddApplicationPart(typeof(DenemeController).Assembly);
        servisler?.Invoke(s);
    });

    public async Task<List<TenantAccess>> ErisimlerAsync(int firma)
    {
        await using var platform = Kimlik.Veritabani.YeniBaglam();
        return await platform.TenantAccesses.Where(e => e.TenantId == firma).ToListAsync();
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
