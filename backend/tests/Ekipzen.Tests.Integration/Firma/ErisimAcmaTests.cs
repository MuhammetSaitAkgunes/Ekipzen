using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Access;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Firma;

public sealed class ErisimAcmaTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string OnayVeren = FirmaFiksturu.OnayVeren;

    [Theory]
    [InlineData(null, "2026-12-24", "ConsentGivenBy")]
    [InlineData("  ", "2026-12-24", "ConsentGivenBy")]
    [InlineData(OnayVeren, null, "ConsentDate")]
    [InlineData(OnayVeren, "0001-01-01", "ConsentDate")]
    [InlineData(OnayVeren, "2999-01-01", "ConsentDate")]
    public async Task OnayVerenKisiYaDaTarihEksikse_MusavireErisimAcilmaz(string? onayVeren, string? tarih, string alan)
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var eposta = KimlikFiksturu.YeniEposta();

        var yanit = await fikstur.ErisimAcAsync(firma.Id, eposta, "Advisor", onayVeren, tarih);

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Errors.Should().ContainKey(alan);
        (await fikstur.ErisimlerAsync(firma.Id)).Should().NotContain(e => e.Role == AccessRole.Advisor);
        fikstur.Kimlik.Epostalar(eposta).Should().BeEmpty("reddedilen istek davet de göndermez");
    }

    [Fact]
    public async Task OnaylaAcilanErisim_OnayiKaydeder_VeHesabiOlmayanMusaviriDavetEder()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var eposta = KimlikFiksturu.YeniEposta();

        (await SonucAsync(await fikstur.MusavirIsteAsync(firma.Id, eposta))).Should().Be(new GrantAccessResult(true, true));

        var token = await DavetiKabulEdipGirAsync(eposta);
        (await GirebilirAsync(firma.Id, token)).Should().BeTrue();
        (await fikstur.ErisimlerAsync(firma.Id)).Should().ContainSingle(e => e.Role == AccessRole.Advisor)
            .Which.Should().Match<TenantAccess>(e =>
                e.ConsentGivenBy == OnayVeren && e.ConsentDate == new DateOnly(2026, 12, 24) && e.RevokedAtUtc == null);
    }

    [Theory]
    [InlineData(null, null, null, "Role")]
    [InlineData("CompanyAdmin", OnayVeren, null, "ConsentGivenBy")]
    [InlineData("CompanyAdmin", null, "2026-12-24", "ConsentDate")]
    public async Task EksikRol_VeYetkiliyeYazilanOnay_Reddedilir(string? rol, string? onayVeren, string? tarih, string alan)
    {
        var firma = await fikstur.KuruluFirmaAsync();

        var yanit = await fikstur.ErisimAcAsync(firma.Id, KimlikFiksturu.YeniEposta(), rol, onayVeren, tarih);

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Errors.Should().ContainKey(alan);
        (await fikstur.ErisimlerAsync(firma.Id)).Should().ContainSingle();
    }

    [Theory]
    [InlineData("Operator")]
    [InlineData("0")]
    [InlineData(1)]
    public async Task TanimsizRol_Reddedilir(object rol)
    {
        var firma = await fikstur.KuruluFirmaAsync();

        (await fikstur.ErisimAcAsync(firma.Id, KimlikFiksturu.YeniEposta(), rol, OnayVeren, "2026-12-24"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Kurulum bittikten sonra süresi dolan davet, erişim isteği tekrarlanarak yenilenir.</summary>
    [Fact]
    public async Task AyniIstekTekrarlaninca_DavetYenilenir_IkinciErisimAcilmaz()
    {
        var eposta = KimlikFiksturu.YeniEposta();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);

        var sonuc = await SonucAsync(await fikstur.ErisimAcAsync(firma.Id, eposta, "CompanyAdmin"));

        sonuc.Should().Be(new GrantAccessResult(AccessOpened: false, InvitationSent: true));
        fikstur.Kimlik.Epostalar(eposta).Should().HaveCount(2);
        (await GirebilirAsync(firma.Id, await DavetiKabulEdipGirAsync(eposta))).Should().BeTrue();
        (await fikstur.ErisimlerAsync(firma.Id)).Should().ContainSingle();

        (await SonucAsync(await fikstur.ErisimAcAsync(firma.Id, eposta, "CompanyAdmin")))
            .Should().Be(new GrantAccessResult(false, false), "parolası olan kişiye davet gitmez");
    }

    [Fact]
    public async Task YanlisYazilanYetkili_Kapatilir_DogrusuAcilir()
    {
        var yanlis = await fikstur.Kimlik.KisiAsync();
        var dogru = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: yanlis);

        (await fikstur.KapatAsync(firma.Id, $" {yanlis.ToUpperInvariant()} ")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await SonucAsync(await fikstur.ErisimAcAsync(firma.Id, dogru, "CompanyAdmin"));

        (await GirebilirAsync(firma.Id, (await fikstur.Kimlik.IkiAdimliGirisAsync(yanlis)).AccessToken)).Should().BeFalse();
        (await GirebilirAsync(firma.Id, (await fikstur.Kimlik.IkiAdimliGirisAsync(dogru)).AccessToken)).Should().BeTrue();
    }

    [Fact]
    public async Task KapatilanMusavirErisimi_KanitOlarakKalir_AyniOnaylaYenidenAcilmaz()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var eposta = KimlikFiksturu.YeniEposta();
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        (await fikstur.KapatAsync(firma.Id, eposta)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fikstur.KapatAsync(firma.Id, eposta)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await fikstur.MusavirIsteAsync(firma.Id, eposta)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        fikstur.Kimlik.Epostalar(eposta).Should().ContainSingle("reddedilen istek daveti de yenilemez");
        (await fikstur.ErisimlerAsync(firma.Id)).Should().ContainSingle(e => e.Role == AccessRole.Advisor)
            .Which.Should().Match<TenantAccess>(e => e.ConsentGivenBy == OnayVeren && e.RevokedAtUtc != null);
    }

    [Theory]
    [InlineData("Başka Yetkili", "2026-12-24")]
    [InlineData(OnayVeren, "2026-12-23")]
    public async Task KapatilanMusavirErisimi_YeniOnaylaAcilir(string onayVeren, string tarih)
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var eposta = await fikstur.Kimlik.KisiAsync();
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        await fikstur.KapatAsync(firma.Id, eposta);

        await SonucAsync(await fikstur.ErisimAcAsync(firma.Id, eposta, "Advisor", onayVeren, tarih));

        (await GirebilirAsync(firma.Id, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken)).Should().BeTrue();
        (await fikstur.ErisimlerAsync(firma.Id)).Count(e => e.Role == AccessRole.Advisor).Should().Be(2);
    }

    /// <summary>Kapanan onay yalnız o kişi ve o firma için geçersizdir.</summary>
    [Fact]
    public async Task KapatilanOnay_BaskaFirmayiVeBaskaKisiyiEtkilemez()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var eposta = await fikstur.Kimlik.KisiAsync();
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        await fikstur.KapatAsync(firma.Id, eposta);

        await fikstur.MusavirYapAsync((await fikstur.KuruluFirmaAsync()).Id, eposta);
        await fikstur.MusavirYapAsync(firma.Id, await fikstur.Kimlik.KisiAsync());
    }

    [Fact]
    public async Task KapatilanYetkili_YenidenAcilabilir()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        await fikstur.KapatAsync(firma.Id, eposta);

        (await SonucAsync(await fikstur.ErisimAcAsync(firma.Id, eposta, "CompanyAdmin"))).AccessOpened.Should().BeTrue();
    }

    [Theory]
    [InlineData("CompanyAdmin", null, null)]
    [InlineData("Advisor", "Başka Biri", "2026-12-24")]
    [InlineData("Advisor", OnayVeren, "2026-12-23")]
    public async Task AcikErisim_BaskaBilgilerleDegistirilemez(string rol, string? onayVeren, string? tarih)
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var eposta = KimlikFiksturu.YeniEposta();
        await fikstur.MusavirYapAsync(firma.Id, eposta);

        (await fikstur.ErisimAcAsync(firma.Id, eposta, rol, onayVeren, tarih)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await fikstur.ErisimlerAsync(firma.Id)).Should().ContainSingle(e => e.Role == AccessRole.Advisor)
            .Which.ConsentGivenBy.Should().Be(OnayVeren);
        fikstur.Kimlik.Epostalar(eposta).Should().ContainSingle();
    }

    [Fact]
    public async Task AyniAndaIkiIstek_TekErisimAcar()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        var eposta = KimlikFiksturu.YeniEposta();
        var bekleyen = new BekleyenEposta();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<IEmailSender>(bekleyen));

        var ilk = Task.Run(() => fikstur.MusavirIsteAsync(firma.Id, eposta, uygulama: uygulama));
        await bekleyen.Geldi.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        bekleyen.Birak.SetResult();

        (await ilk).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await fikstur.ErisimlerAsync(firma.Id)).Should().ContainSingle(e => e.Role == AccessRole.Advisor);
    }

    [Fact]
    public async Task OlmayanYaDaKurulumuBitmemisFirmaya_ErisimAcilmaz()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        await fikstur.DurumYazAsync(firma.Id, TenantStatus.Provisioning);
        var eposta = KimlikFiksturu.YeniEposta();

        (await fikstur.MusavirIsteAsync(firma.Id, eposta)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await fikstur.MusavirIsteAsync(int.MaxValue, eposta)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        fikstur.Kimlik.Epostalar(eposta).Should().BeEmpty();
    }

    /// <summary>Firma yetkilisi de müşavir de erişim yönetemez; bunu yalnız operatör yapar.</summary>
    [Fact]
    public async Task KullaniciOturumuYaDaYanlisAnahtar_ErisimYonetemez()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var token = (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
        var adres = $"/api/operator/firmalar/{firma.Id}/erisimler";

        foreach (var uc in new[] { adres, $"{adres}/kapat" })
        {
            (await fikstur.Kimlik.GonderAsync(uc, new { email = eposta }, token))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await fikstur.OperatorAsync(uc, new { email = eposta }, "yanlis-anahtar-yanlis-anahtar-yanlis"))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        (await GirebilirAsync(firma.Id, token)).Should().BeTrue();
    }

    private async Task<bool> GirebilirAsync(int firma, string token)
    {
        var kod = (await fikstur.Kimlik.GetirAsync($"/api/firmalar/{firma}", token)).StatusCode;
        kod.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound);
        return kod == HttpStatusCode.OK;
    }

    private async Task<string> DavetiKabulEdipGirAsync(string eposta)
    {
        (await fikstur.Kimlik.GonderAsync("/api/auth/accept-invite", new
        {
            email = eposta,
            token = fikstur.Kimlik.DavetTokeni(eposta),
            password = KimlikFiksturu.Parola,
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        return (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
    }

    private static async Task<GrantAccessResult> SonucAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<GrantAccessResult>())!;
    }

    private sealed record Sorun(Dictionary<string, string[]> Errors);
}
