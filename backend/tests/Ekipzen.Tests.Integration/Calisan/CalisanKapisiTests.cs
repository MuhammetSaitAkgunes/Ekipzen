using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ekipzen.Application.Features.Access;
using Ekipzen.Application.Features.Auth;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Calisan;

/// <summary>Çalışan yalnız kendi kaydına ulaşır: gerçek erişim kapısı, gerçek SQL Server.</summary>
public sealed partial class CalisanKapisiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string FirmaOneki = "api/firmalar/{firmaId:int}";
    private const string KendiOneki = FirmaOneki + "/ben";

    /// <summary>
    /// Çalışanın ulaştığı uçların tamamı. Listeye eklemeden önce iki şeye bakın: uç personel numarasını istekten değil
    /// ICurrentEmployee'den almalı, yanıtı da yalnız çalışana açık alanları taşıyan kendi türünden olmalı.
    /// </summary>
    [Fact]
    public void CalisanaAcikUclar_YalnizBunlardir() =>
        Uclar(fikstur.Kimlik.Uygulama)
            .Where(uc => uc.Adres.StartsWith(KendiOneki, StringComparison.Ordinal))
            .Select(uc => $"{uc.Yontem} {uc.Adres[FirmaOneki.Length..]}")
            .Should().BeEquivalentTo(
                "GET /ben",
                "GET /ben/izin-turleri",
                "GET /ben/izinler",
                "POST /ben/izinler",
                "POST /ben/izinler/{izinId:int}/geri-al",
                "GET /ben/belge-turleri",
                "GET /ben/belgeler",
                "POST /ben/belgeler",
                "POST /ben/belgeler/{gonderiId:int}/geri-al",
                "GET /ben/belgeler/{gonderiId:int}/dosya",
                "GET /ben/dosyam/{belgeId:int}/dosya",
                "GET /ben/bordrolar",
                "GET /ben/bordrolar/{ay}");

    /// <summary>
    /// Kabul ölçütü: yeni yazılan firma ucu çalışana kapalı doğar. Bütün firma uçlarını uygulamadan kendisi bulur;
    /// yetkiye hiç bakmayan deneme uçları da aralarındadır.
    /// </summary>
    [Fact]
    public async Task FirmaninButunUclari_CalisanaKapalidir_KendiUclariDaYetkiliye()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        await TestSunucusu.CalistirAsync(yetkili.Firma.DatabaseName, DenemeKaydi.TabloAc);
        await using var uygulama = fikstur.DenemeUygulamasi();
        var uclar = Uclar(uygulama).Where(uc => uc.Adres.StartsWith(FirmaOneki, StringComparison.Ordinal)).ToList();
        uclar.Should().HaveCountGreaterThan(40).And.Contain(uc => uc.Adres.EndsWith("/deneme"));

        foreach (var (yontem, adres) in uclar)
        {
            var kapali = adres.StartsWith(KendiOneki, StringComparison.Ordinal)
                ? (Kisi)(yetkili with { Uygulama = uygulama })
                : calisan with { Uygulama = uygulama };
            var yol = Parametre().Replace(adres.Replace("{firmaId:int}", $"{yetkili.Firma.Id}"), "1");

            var yanit = await kapali.GonderAsync(new HttpMethod(yontem), $"/{yol}");

            yanit.StatusCode.Should().Be(HttpStatusCode.NotFound, $"{yontem} {adres} bu role kapalı olmalı");
            (await Kisi.SorunAsync(yanit)).Title.Should().Be("Firma bulunamadı.");
        }

        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK, "aynı çalışan kendi kaydına girer");
    }

    /// <summary>Firma numarası taşımayan uçlar bütün firmaları kişinin erişimlerinden bulur; çalışanınki onlardan değildir.</summary>
    [Fact]
    public async Task ButunFirmalariOkuyanUclar_CalisaninFirmasiniOkumaz()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur, "Uydurma A.Ş.");
        var calisan = await yetkili.CalisanAsync();
        await yetkili.PersonelEkleAsync("Başka");

        foreach (var adres in new[] { "/api/eksik-belgeler", "/api/firmalar/belge-sureleri" })
        {
            (await (await yetkili.GetirAsync(adres)).Content.ReadAsStringAsync()).Should().Contain("Uydurma");
            (await (await calisan.GetirAsync(adres)).Content.ReadAsStringAsync()).Should().NotContain("Uydurma");
        }

        (await calisan.OkuAsync<List<CompanyListItemDto>>("/api/firmalar"))
            .Should().ContainSingle().Which.Role.Should().Be(AccessRole.Employee);
    }

    /// <summary>
    /// Kabul ölçütü: çalışan hiçbir uçtan başka kişinin ya da firmanın verisine ulaşamaz. Her firmanın numaraları 1'den
    /// başladığı için iki firmada da aynı numaralar vardır.
    /// </summary>
    [Fact]
    public async Task BaskaKisininVeFirmaninKaydina_AyniNumaraylaDaUlasilamaz()
    {
        var a = await FirmaTarafi.YetkiliAsync(fikstur);
        var b = await FirmaTarafi.YetkiliAsync(fikstur);
        await DuzenYazAsync(a);
        await DuzenYazAsync(b);
        var ayse = await a.CalisanAsync();
        var can = await a.CalisanAsync(await a.PersonelEkleAsync("Can"));
        var komsu = await b.CalisanAsync();
        komsu.Personel.Should().Be(ayse.Personel, "denemenin anlamı numaraların aynı olmasına bağlı");
        var izin = await ayse.IzinIsteAsync("2027-03-01", "2027-03-02", not: "ayşenin-notu");
        var gonderi = await ayse.GonderAsync();
        var dosyada = await a.ArsiveEkleAsync(ayse.Personel, "sgk_entry");

        foreach (var baskasi in new[] { can, komsu })
        {
            (await baskasi.IzinlerAsync()).Requests.Should().BeEmpty();
            (await baskasi.BelgelerAsync()).Should().BeEquivalentTo(new { Submissions = Array.Empty<object>(), OnFile = Array.Empty<object>() });
            HttpResponseMessage[] denemeler =
            [
                await baskasi.IzinGeriAlAsync(izin.Id, izin.Version),
                await baskasi.PostaAsync($"ben/belgeler/{gonderi.Id}/geri-al"),
                await baskasi.GetirAsync($"ben/belgeler/{gonderi.Id}/dosya"),
                await baskasi.GetirAsync($"ben/dosyam/{dosyada.Id}/dosya"),
                await (komsu with { Token = can.Token }).KapiAsync(),
                await (can with { Token = komsu.Token }).KapiAsync(),
            ];
            denemeler.Select(d => d.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.NotFound);
        }

        (await ayse.IzinlerAsync()).Requests.Should().ContainSingle().Which.Status.Should().Be(izin.Status);
        (await ayse.GetirAsync($"ben/dosyam/{dosyada.Id}/dosya")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await a.KabulAsync(can.Personel, gonderi.Id, new DocumentDetails { Type = "health_report" }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound, "firma da belgeyi başka personele yazamaz");
        (await b.GelenlerAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task KendiKaydi_YalnizAcikAlanlariTasir()
    {
        var calisan = await (await FirmaTarafi.YetkiliAsync(fikstur)).CalisanAsync();

        using var kayit = JsonDocument.Parse(await (await calisan.KapiAsync()).Content.ReadAsStringAsync());

        kayit.RootElement.EnumerateObject().Select(o => o.Name)
            .Should().BeEquivalentTo("companyName", "firstName", "lastName", "jobTitle", "hireDate");
    }

    /// <summary>Aynı kişi iki firmanın çalışanı ve birinin de yetkilisi: her kapı yalnız kendi kaydını açar.</summary>
    [Fact]
    public async Task BirKisi_IkiFirmadaCalisanVeBirindeYetkiliOlabilir()
    {
        var ofis = await FirmaTarafi.YetkiliAsync(fikstur, "Ofis Ltd.");
        var dukkan = await FirmaTarafi.YetkiliAsync(fikstur, "Dükkan Ltd.");
        var ofiste = await ofis.CalisanAsync(await ofis.PersonelEkleAsync("Ofisteki"), ofis.Eposta, ofis.Token);
        await dukkan.PersonelEkleAsync("Önceki");
        var dukkanda = await dukkan.CalisanAsync(await dukkan.PersonelEkleAsync("Dükkandaki"), ofis.Eposta, ofis.Token);

        (await AdAsync(ofiste)).Should().Be("Ofisteki");
        (await AdAsync(dukkanda)).Should().Be("Dükkandaki");
        (await ofis.GetirAsync("izinler")).StatusCode.Should().Be(HttpStatusCode.OK, "yetkili erişimi yerinde durur");
        (await dukkanda.GetirAsync("izinler")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ofis.OkuAsync<List<CompanyListItemDto>>("/api/firmalar")).Select(f => (f.Name, f.Role)).Should().BeEquivalentTo(
        [
            ("Ofis Ltd.", AccessRole.CompanyAdmin), ("Ofis Ltd.", AccessRole.Employee), ("Dükkan Ltd.", AccessRole.Employee),
        ]);

        (await ofis.GirisiKapatAsync(ofiste.Personel)).EnsureSuccessStatusCode();
        (await ofiste.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ofis.GetirAsync("izinler")).StatusCode.Should().Be(HttpStatusCode.OK, "çalışan girişi kapanınca yetkili kalır");
        (await dukkanda.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Operatörün kapatması firmadaki bütün kapıları kapatır: kapatılan kişinin başka rolle kalması beklenmez.</summary>
    [Fact]
    public async Task OperatorKapatinca_KisininFirmadakiButunErisimleriKapanir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var kendisi = await yetkili.CalisanAsync(eposta: yetkili.Eposta, token: yetkili.Token);

        (await fikstur.KapatAsync(yetkili.Firma.Id, yetkili.Eposta)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await kendisi.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yetkili.GetirAsync("izinler")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Karar 28.12.2026: çalışan kod kurmadan kendi kaydına girer, isterse kurar. Firmanın verisi yine kapalıdır.</summary>
    [Fact]
    public async Task YalnizCalisanOlan_KodKurmadanGirer_IsterseKurar()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var (kodsuz, oturum) = await KodsuzCalisanAsync(yetkili);

        (oturum.TwoFactorEnabled, oturum.TwoFactorRequired).Should().Be((false, false));
        (await kodsuz.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
        (await kodsuz.OkuAsync<List<CompanyListItemDto>>("/api/firmalar")).Should().ContainSingle();
        (await kodsuz.GetirAsync("izinler")).StatusCode.Should().Be(HttpStatusCode.NotFound, "firmanın verisi yine kapalıdır");

        (await yetkili.GirisiKapatAsync(kodsuz.Personel)).EnsureSuccessStatusCode();
        (await kodsuz.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound, "girişi kapanandan kurulum istenmez");
        (await kodsuz.OkuAsync<List<CompanyListItemDto>>("/api/firmalar")).Should().BeEmpty();
        await yetkili.CalisanAsync(kodsuz.Personel, kodsuz.Eposta, kodsuz.Token);

        var kodlu = kodsuz with { Token = (await fikstur.Kimlik.IkiAdimliGirisAsync(kodsuz.Eposta)).AccessToken };
        (await kodlu.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
        (await kodsuz.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "kodsuz açılmış oturum kapanır");
        (await fikstur.Kimlik.GirisDeneAsync(kodsuz.Eposta, KimlikFiksturu.Parola)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "kuran kişiden artık her girişte istenir");
    }

    /// <summary>
    /// Çalışan rolü yetkili hesabın korumasını düşürmez: aynı hesap başka bir firmada yetkili ya da müşavirse çalışan
    /// olduğu yerde de kod istenir. O rol sonradan verilirse açık oturumun sonraki isteği durur, kapatılırsa zorunluluk kalkar.
    /// </summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task BaskaFirmadaYetkiliYaDaMusavirse_CalisanOlduguYerdeDeKodIstenir(AccessRole rol)
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var (kodsuz, _) = await KodsuzCalisanAsync(yetkili);
        (await kodsuz.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
        var oteki = await fikstur.KuruluFirmaAsync();
        (rol == AccessRole.Advisor
            ? await fikstur.MusavirIsteAsync(oteki.Id, kodsuz.Eposta)
            : await fikstur.ErisimAcAsync(oteki.Id, kodsuz.Eposta, "CompanyAdmin")).EnsureSuccessStatusCode();

        foreach (var adres in new[] { "ben", "ben/izinler", "/api/firmalar", $"/api/firmalar/{oteki.Id}/izinler" })
        {
            var yanit = await kodsuz.GetirAsync(adres);
            yanit.StatusCode.Should().Be(HttpStatusCode.Forbidden, adres);
            (await Kisi.SorunAsync(yanit)).Code.Should().Be("two_factor_setup_required");
        }

        (await fikstur.Kimlik.GirisAsync(kodsuz.Eposta)).User.TwoFactorRequired.Should().BeTrue();

        (await fikstur.KapatAsync(oteki.Id, kodsuz.Eposta)).EnsureSuccessStatusCode();
        (await kodsuz.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Operator_CalisanErisimiAcamaz()
    {
        var firma = await fikstur.KuruluFirmaAsync();

        (await fikstur.ErisimAcAsync(firma.Id, KimlikFiksturu.YeniEposta(), "Employee"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "personel numarası olmadan kimin kaydını göreceği belli olmaz");
        (await fikstur.ErisimlerAsync(firma.Id)).Should().NotContain(e => e.Role == AccessRole.Employee);
    }

    private async Task<(CalisanKisi Calisan, UserDto Oturum)> KodsuzCalisanAsync(FirmaTarafi yetkili)
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        (await fikstur.Kimlik.GirisAsync(eposta)).User.TwoFactorRequired.Should().BeTrue("henüz çalışan değil");
        var calisan = await yetkili.CalisanAsync(eposta: eposta, token: string.Empty);
        var oturum = await fikstur.Kimlik.GirisAsync(eposta);
        return (calisan with { Token = oturum.AccessToken }, oturum.User);
    }

    private static async Task<string> AdAsync(CalisanKisi calisan) =>
        (await calisan.OkuAsync<Application.Features.Self.MyProfileDto>("ben")).FirstName;

    private static async Task DuzenYazAsync(FirmaTarafi firma) =>
        (await new Izinler(firma.Fikstur, firma.Firma, firma.Token, 0).DuzenYazAsync(Izinler.DuzenGunu, Izinler.Hafta()))
            .EnsureSuccessStatusCode();

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parametre();

    private static IEnumerable<(string Yontem, string Adres)> Uclar(WebApplicationFactory<Program> uygulama) =>
        uygulama.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(uc => (
                uc.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0] ?? "GET",
                uc.RoutePattern.RawText!.TrimStart('/')));
}
