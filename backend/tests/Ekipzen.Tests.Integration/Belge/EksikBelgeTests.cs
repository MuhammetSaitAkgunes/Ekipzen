using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Belge;

/// <summary>Eksik belge listesi: gerçek SQL Server, gerçek yükleme ve gerçek erişim kapısıyla. Kişiler uydurmadır.</summary>
public sealed class EksikBelgeTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string ButunFirmalar = "/api/eksik-belgeler";
    private static readonly DateOnly Giris = new(2025, 1, 6);
    private static readonly string[] HerPersonelde =
        ["identity_card", "employment_contract", "sgk_entry", "privacy_notice", "health_report", "safety_training"];

    /// <summary>Kabul ölçütü: müşavir girebildiği firmaları tek listede görür, firma yetkilisi yalnız kendi firmasını.</summary>
    [Fact]
    public async Task Musavir_FirmalariniTekListedeGorur_FirmaYetkilisiYalnizKendininkini()
    {
        var (musavir, yetkili) = (await KisiAsync(), await KisiAsync());
        var a = await fikstur.KuruluFirmaAsync("A Ltd.", yetkili.Eposta);
        var b = await fikstur.KuruluFirmaAsync("B Ltd.");
        var yetkisiz = await fikstur.KuruluFirmaAsync("C Ltd.");
        await fikstur.MusavirYapAsync(a.Id, musavir.Eposta);
        await fikstur.MusavirYapAsync(b.Id, musavir.Eposta);
        await PersonelAsync(musavir, a, "Ayşe");
        await PersonelAsync(musavir, b, "Burak");

        var hepsi = await HepsiAsync(musavir);
        hepsi.Companies.Select(f => (f.Id, f.Name, f.Available, Kisi: f.Employees.Single().FirstName)).Should().Equal(
            (a.Id, "A Ltd.", true, "Ayşe"), (b.Id, "B Ltd.", true, "Burak"));
        hepsi.Companies.Should().AllSatisfy(f => f.Employees.Single().Missing.Should().Equal(HerPersonelde));

        (await HepsiAsync(yetkili)).Companies.Select(f => f.Id).Should().Equal(a.Id);
        (await FirmaAsync(yetkili, a)).Employees.Should().ContainSingle().Which.FirstName.Should().Be("Ayşe");
        (await GetirAsync(yetkili, FirmaAdresi(b))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetirAsync(musavir, FirmaAdresi(yetkisiz))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Kabul ölçütü: elle eksik kaydı yoktur; yüklenen belge listeden düşer, geri çekilen geri gelir.</summary>
    [Fact]
    public async Task BelgeYuklenince_ListedenDuser_GeriCekilinceDoner()
    {
        var (kisi, firma) = await FirmaliKisiAsync();
        var personel = await PersonelAsync(kisi, firma, "Ayşe");
        foreach (var tur in HerPersonelde.Skip(1))
        {
            await YukleAsync(kisi, firma, personel, tur);
        }

        (await FirmaAsync(kisi, firma)).Employees.Should().ContainSingle().Which.Missing.Should().Equal("identity_card");

        var belge = await YukleAsync(kisi, firma, personel, "identity_card");
        (await FirmaAsync(kisi, firma)).Employees.Should().BeEmpty();
        (await HepsiAsync(kisi)).Companies.Should().ContainSingle().Which.Employees.Should().BeEmpty();

        await GonderAsync(kisi, $"{BelgeAdresi(firma, personel)}/{belge}/geri-cek", JsonContent.Create(new { reason = "yanlış dosya" }));
        (await FirmaAsync(kisi, firma)).Employees.Should().ContainSingle().Which.Missing.Should().Equal("identity_card");
    }

    /// <summary>Kabul ölçütü: süresi dolmuş zorunlu belge eksikten ayrı durur, yenisi yüklenince uyarı kalkar.</summary>
    [Fact]
    public async Task SuresiDolanBelge_AyriGorunur_YenisiYuklenirseKalkar()
    {
        var (kisi, firma) = await FirmaliKisiAsync();
        var personel = await PersonelAsync(kisi, firma, "Ayşe");
        await YukleAsync(kisi, firma, personel, "health_report", new DateOnly(2026, 3, 1));

        var once = (await FirmaAsync(kisi, firma)).Employees.Single();
        once.Expired.Should().Equal(new ExpiredDocument("health_report", new DateOnly(2026, 3, 1)));
        once.Missing.Should().NotContain("health_report");

        await YukleAsync(kisi, firma, personel, "health_report", new DateOnly(2099, 1, 1));
        (await FirmaAsync(kisi, firma)).Employees.Single().Expired.Should().BeEmpty();
    }

    /// <summary>Son tarihi bugün olan belge geçerlidir; gün Türkiye saatine göre değişir.</summary>
    [Fact]
    public async Task SuresiBugunDolanBelge_YarinUyariVerir()
    {
        var (kisi, firma) = await FirmaliKisiAsync();
        var personel = await PersonelAsync(kisi, firma, "Ayşe");
        var gun = new DateOnly(2027, 5, 10);
        await YukleAsync(kisi, firma, personel, "health_report", gun);

        (await SaatteOkuAsync(kisi, firma, new DateTimeOffset(2027, 5, 10, 20, 59, 0, TimeSpan.Zero)))
            .Expired.Should().BeEmpty();
        (await SaatteOkuAsync(kisi, firma, new DateTimeOffset(2027, 5, 10, 21, 1, 0, TimeSpan.Zero)))
            .Expired.Should().Equal(new ExpiredDocument("health_report", gun));
    }

    /// <summary>Ayrılanın dosyası da tam olmalıdır, ama biten belgesi yenilenemez. Çalışanlardan sonra gelir.</summary>
    [Fact]
    public async Task Ayrilan_CalisanlardanSonraGelir_CikisBildirgesiIstenir_SuresiDolanSayilmaz()
    {
        var (kisi, firma) = await FirmaliKisiAsync();
        var ayrilan = await PersonelAsync(kisi, firma, "Ali", ayrilis: new DateOnly(2026, 6, 30));
        await PersonelAsync(kisi, firma, "Zeynep");
        await YukleAsync(kisi, firma, ayrilan, "health_report", new DateOnly(2026, 3, 1));

        var liste = (await FirmaAsync(kisi, firma)).Employees;

        liste.Select(p => p.FirstName).Should().Equal("Zeynep", "Ali");
        liste[0].Missing.Should().NotContain("sgk_exit");
        liste[1].TerminationDate.Should().Be(new DateOnly(2026, 6, 30));
        liste[1].Missing.Should().Equal([.. HerPersonelde.Except(["health_report"]), "sgk_exit"]);
        liste[1].Expired.Should().BeEmpty();
    }

    /// <summary>Kabul ölçütü: açılamayan firma listeyi düşürmez, okunamadığı görünür.</summary>
    [Fact]
    public async Task OkunamayanFirma_OtekileriDusurmez()
    {
        var kisi = await KisiAsync();
        var kapali = await fikstur.KuruluFirmaAsync("A Kapalı", kisi.Eposta);
        var acik = await fikstur.KuruluFirmaAsync("B Açık", kisi.Eposta);
        await PersonelAsync(kisi, kapali, "Ayşe");
        await PersonelAsync(kisi, acik, "Burak");
        await fikstur.DurumYazAsync(kapali.Id, TenantStatus.Frozen);

        (await HepsiAsync(kisi)).Companies.Select(f => (f.Id, f.Available, f.Employees.Count)).Should().Equal(
            (kapali.Id, false, 0), (acik.Id, true, 1));
        (await GetirAsync(kisi, FirmaAdresi(kapali))).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    /// <summary>Kabul ölçütü: sorgu sayısı personel ve belge sayısıyla artmaz.</summary>
    [Fact]
    public async Task SorguSayisi_PersonelSayisiylaArtmaz()
    {
        var (kisi, firma) = await FirmaliKisiAsync();
        var sayan = new SorguSayan();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(sayan)));
        await PersonelAsync(kisi, firma, "Ayşe");
        var tekKiside = await SayAsync();

        for (var i = 0; i < 20; i++)
        {
            await YukleAsync(kisi, firma, await PersonelAsync(kisi, firma, $"Kişi {i}"), "sgk_entry");
        }

        (await SayAsync()).Should().Be(tekKiside);
        tekKiside.Should().BePositive("sayaç sorguları görmüyorsa deneme bir şey kanıtlamaz");

        async Task<int> SayAsync()
        {
            sayan.Sayi = 0;
            (await GetirAsync(kisi, FirmaAdresi(firma), uygulama)).StatusCode.Should().Be(HttpStatusCode.OK);
            return sayan.Sayi;
        }
    }

    /// <summary>Ekran bu biçime göre yazılır.</summary>
    [Fact]
    public async Task Yanit_SozlesilenBicimdedir()
    {
        var (kisi, firma) = await FirmaliKisiAsync();
        var personel = await PersonelAsync(kisi, firma, "Ayşe");
        foreach (var tur in HerPersonelde.SkipLast(2))
        {
            await YukleAsync(kisi, firma, personel, tur);
        }

        await YukleAsync(kisi, firma, personel, "health_report", new DateOnly(2026, 3, 1));

        var yanit = await (await GetirAsync(kisi, ButunFirmalar)).Content.ReadFromJsonAsync<JsonElement>();

        yanit.GetProperty("companies").GetRawText().Should().Be(
            $$"""
            [{"id":{{firma.Id}},"name":"{{firma.Name}}","available":true,"employees":[{"id":{{personel}},"firstName":"Ayşe","lastName":"Uydurma","terminationDate":null,"missing":["safety_training"],"expired":[{"type":"health_report","expiresOn":"2026-03-01"}]}]}]
            """);
        yanit.GetProperty("types").EnumerateArray().Select(t => t.GetProperty("code").GetString())
            .Should().Equal([.. HerPersonelde, "sgk_exit"]);
        yanit.GetProperty("types")[0].GetRawText().Should().Be("""{"code":"identity_card","name":"Kimlik fotokopisi"}""");
    }

    private static string FirmaAdresi(Tenant firma) => $"/api/firmalar/{firma.Id}/eksik-belgeler";

    private static string BelgeAdresi(Tenant firma, int personel) =>
        $"/api/firmalar/{firma.Id}/personel/{personel}/belgeler";

    private async Task<Kisi> KisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return new Kisi(eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<(Kisi Kisi, Tenant Firma)> FirmaliKisiAsync()
    {
        var kisi = await KisiAsync();
        return (kisi, await fikstur.KuruluFirmaAsync(eposta: kisi.Eposta));
    }

    private async Task<int> PersonelAsync(Kisi kisi, Tenant firma, string ad, DateOnly? ayrilis = null)
    {
        var kart = new EmployeeCard { FirstName = ad, LastName = "Uydurma", HireDate = Giris, TerminationDate = ayrilis };
        var yanit = await GonderAsync(kisi, $"/api/firmalar/{firma.Id}/personel",
            JsonContent.Create(new { requestId = Guid.NewGuid(), employee = kart }, options: FirmaFiksturu.Json));
        return (await yanit.Content.ReadFromJsonAsync<EmployeeDto>(FirmaFiksturu.Json))!.Id;
    }

    private async Task<int> YukleAsync(Kisi kisi, Tenant firma, int personel, string tur, DateOnly? sonTarih = null)
    {
        var yanit = await GonderAsync(kisi, BelgeAdresi(firma, personel), new MultipartFormDataContent
        {
            { new StringContent($"{Guid.NewGuid()}"), "requestId" },
            { new StringContent(tur), "type" },
            { new StringContent($"{sonTarih:yyyy-MM-dd}"), "expiresOn" },
            { new ByteArrayContent("%PDF-1.7 uydurma"u8.ToArray()), "file", "belge.pdf" },
        });
        return (await yanit.Content.ReadFromJsonAsync<EmployeeDocumentDto>(FirmaFiksturu.Json))!.Id;
    }

    private async Task<HttpResponseMessage> GonderAsync(Kisi kisi, string adres, HttpContent govde)
    {
        using var istemci = fikstur.Kimlik.Uygulama.CreateClient();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", kisi.Token);
        var yanit = await istemci.PostAsync(adres, govde);
        yanit.IsSuccessStatusCode.Should().BeTrue(await yanit.Content.ReadAsStringAsync());
        return yanit;
    }

    private Task<HttpResponseMessage> GetirAsync(
        Kisi kisi, string adres, WebApplicationFactory<Program>? uygulama = null) =>
        fikstur.Kimlik.GetirAsync(adres, kisi.Token, uygulama);

    private async Task<AllGapsDto> HepsiAsync(Kisi kisi) =>
        await OkuAsync<AllGapsDto>(await GetirAsync(kisi, ButunFirmalar));

    private async Task<CompanyGapsDto> FirmaAsync(Kisi kisi, Tenant firma) =>
        await OkuAsync<CompanyGapsDto>(await GetirAsync(kisi, FirmaAdresi(firma)));

    private static async Task<T> OkuAsync<T>(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<T>(FirmaFiksturu.Json))!;
    }

    /// <summary>Yalnız eksikleri okuyan sınıfın saatini değiştirir; oturumun süresi gerçek saatle sayılır.</summary>
    private async Task<EmployeeGapsDto> SaatteOkuAsync(Kisi kisi, Tenant firma, DateTimeOffset an)
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddScoped<IDocumentGapReader>(p =>
            new Infrastructure.Documents.DocumentGapReader(p.GetRequiredService<TenantDbContext>(), new SabitSaat(an))));
        return (await OkuAsync<CompanyGapsDto>(await GetirAsync(kisi, FirmaAdresi(firma), uygulama))).Employees.Single();
    }

    private sealed record Kisi(string Eposta, string Token);

    private sealed class SabitSaat(DateTimeOffset an) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => an;
    }

    private sealed class SorguSayan : DbCommandInterceptor
    {
        public int Sayi { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Sayi++;
            return ValueTask.FromResult(result);
        }
    }
}
