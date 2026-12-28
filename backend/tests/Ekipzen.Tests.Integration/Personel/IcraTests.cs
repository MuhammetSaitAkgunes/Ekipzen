using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Personel;

/// <summary>İcra uçları, gerçek SQL Server ve gerçek erişim kapısıyla. Kişiler ve dosyalar uydurmadır.</summary>
public sealed class IcraTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private static readonly GarnishmentCard Takip = new()
    {
        Office = "Deneme 3. İcra Dairesi",
        FileNumber = "2026/90001 Esas",
        Creditor = "Uydurma Alacak A.Ş.",
        ServedOn = new DateOnly(2026, 10, 5),
        DeductionType = DeductionType.Enforcement,
        DebtAmount = 48_250.75m,
        Rate = "1/4",
        Status = GarnishmentStatus.Open,
    };

    private static readonly GarnishmentCard Nafaka = new()
    {
        Office = "Deneme 1. İcra Dairesi",
        FileNumber = "2026/90002 Esas",
        ServedOn = new DateOnly(2026, 11, 2),
        DeductionType = DeductionType.Alimony,
        Rate = "1/4",
        MonthlyAmount = 6_000m,
        Status = GarnishmentStatus.Open,
    };

    /// <summary>Kabul ölçütü: firma yetkilisi de müşavir de iki dosya girer, sırasını ve durumunu görür, düzeltir.</summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task IkiDosya_GirilirSiralanirDuzeltilir(AccessRole rol)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: rol == AccessRole.CompanyAdmin ? eposta : null);
        if (rol == AccessRole.Advisor)
        {
            await fikstur.MusavirYapAsync(firma.Id, eposta);
        }

        var dosyalar = await PersonelEkleAsync(new Dosyalar(fikstur, firma, token, 0));
        (await dosyalar.ListeleAsync()).Should().BeEmpty();

        var takip = await dosyalar.EkleAsync(Takip);
        var nafaka = await dosyalar.EkleAsync(Nafaka);
        takip.Garnishment.Should().Be(Takip);
        (await dosyalar.ListeleAsync()).Should().BeEquivalentTo([takip, nafaka], o => o.WithStrictOrdering());

        await dosyalar.SiralaAsync([takip.Id, nafaka.Id], [nafaka.Id, takip.Id]);
        var guncel = (await dosyalar.ListeleAsync()).Single(d => d.Id == takip.Id);
        var durdurulan = Takip with { Status = GarnishmentStatus.Suspended, DebtAmount = 30_000m, Creditor = null };
        (await KayitAsync(await dosyalar.DuzeltAsync(guncel, durdurulan))).Garnishment.Should().Be(durdurulan);

        (await dosyalar.ListeleAsync()).Select(d => d.Garnishment).Should().Equal([Nafaka, durdurulan], "duran dosya sırasını korur");
    }

    /// <summary>Kabul ölçütü: öteki firmadan görünmez. İki firmada da aynı numaralı personel vardır.</summary>
    [Fact]
    public async Task OtekiFirmadanVeBaskaPersonelden_GorunmezDegistirilemez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await MusavirinFirmasiAsync("A Ltd.", eposta, token);
        var b = await MusavirinFirmasiAsync("B Ltd.", eposta, token);
        a.Personel.Should().Be(b.Personel, "denemenin anlamı numaraların aynı olmasına bağlı");
        var kayit = await a.EkleAsync(Takip);
        var komsu = await PersonelEkleAsync(a);

        foreach (var baska in new[] { b, komsu })
        {
            (await baska.ListeleAsync()).Should().BeEmpty();
            (await baska.DuzeltAsync(kayit, Takip with { DebtAmount = 1 })).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await baska.SiralaDeneAsync([kayit.Id], [kayit.Id])).StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        var olmayan = b with { Personel = komsu.Personel };
        (await olmayan.GetirAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await olmayan.EkleDeneAsync(Takip)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await a.ListeleAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(kayit);
    }

    [Fact]
    public async Task Sira_BaskasiDegistirdiyseReddedilir_YinelenenIstekKabulEdilir()
    {
        var dosyalar = await DosyalarAsync();
        var (a, b, c) = (await EkleAsync(dosyalar, 1), await EkleAsync(dosyalar, 2), await EkleAsync(dosyalar, 3));

        (await dosyalar.SiralaAsync([a, b, c], [c, a, b])).Select(d => d.Id).Should().Equal(c, a, b);
        (await dosyalar.SiralaAsync([a, b, c], [c, a, b])).Select(d => d.Id).Should().Equal([c, a, b], "yanıtı ulaşmayan istek yinelenir");
        (await SorunAsync(await dosyalar.SiralaDeneAsync([a, b, c], [b, a, c]))).Code.Should().Be("record_changed");
        (await dosyalar.SiralaDeneAsync([c, a, b], [c, a])).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await dosyalar.SiralaDeneAsync([c, a, b], [c, a, a])).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await dosyalar.ListeleAsync()).Select(d => d.Id).Should().Equal(c, a, b);
    }

    [Fact]
    public async Task AyniAndaEklemeVeSiralama_SirayiBozmaz()
    {
        var dosyalar = await DosyalarAsync();
        var (a, b) = (await EkleAsync(dosyalar, 1), await EkleAsync(dosyalar, 2));

        var eklemeler = Enumerable.Range(3, 8).Select(no => EkleAsync(dosyalar, no)).ToList();
        var siralamalar = Enumerable.Range(0, 4).Select(_ => dosyalar.SiralaDeneAsync([a, b], [b, a])).ToList();
        var eklenenler = await Task.WhenAll(eklemeler);
        (await Task.WhenAll(siralamalar)).Select(y => y.StatusCode)
            .Should().OnlyContain(kod => kod == HttpStatusCode.OK || kod == HttpStatusCode.Conflict);

        (await dosyalar.ListeleAsync()).Select(d => d.Id).Should().BeEquivalentTo([a, b, .. eklenenler]);
        (await TestSunucusu.OkuAsync<int>(
            dosyalar.Firma.DatabaseName, "SELECT COUNT(DISTINCT SortOrder) FROM Garnishments")).Should().Be(10);
    }

    [Fact]
    public async Task KapananDosya_SilinmezSiradanCikar_YenidenAcilincaSonaGecer()
    {
        var dosyalar = await DosyalarAsync();
        var ilk = await dosyalar.EkleAsync(Takip);
        var ikinci = await dosyalar.EkleAsync(Nafaka);
        var kapali = Takip with { Status = GarnishmentStatus.Closed, ClosedOn = new DateOnly(2026, 12, 1) };

        var kapanan = await KayitAsync(await dosyalar.DuzeltAsync(ilk, kapali));

        (await dosyalar.ListeleAsync()).Select(d => d.Garnishment).Should().Equal(Nafaka, kapali);
        (await dosyalar.SiralaDeneAsync([ilk.Id, ikinci.Id], [ikinci.Id, ilk.Id])).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "kapanan dosyanın sırası yoktur");
        (await dosyalar.SilDeneAsync(ilk)).StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);

        await KayitAsync(await dosyalar.DuzeltAsync(kapanan, Takip));
        (await dosyalar.ListeleAsync()).Select(d => d.Id).Should().Equal(ikinci.Id, ilk.Id);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("1234567.89")]
    [InlineData("999999999.99")]
    public async Task Tutar_KurusKaybetmez(string yazilan)
    {
        var tutar = decimal.Parse(yazilan, System.Globalization.CultureInfo.InvariantCulture);
        var dosyalar = await OrtakDosyalarAsync();

        await dosyalar.EkleAsync(Takip with { FileNumber = yazilan, DebtAmount = tutar, MonthlyAmount = tutar });

        var okunan = (await dosyalar.ListeleAsync()).Single(d => d.Garnishment.FileNumber == yazilan).Garnishment;
        (okunan.DebtAmount, okunan.MonthlyAmount).Should().Be((tutar, tutar));
        (await dosyalar.EkleDeneAsync(Takip with { FileNumber = "kuruştan küçük", DebtAmount = tutar + 0.001m }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "sessizce yuvarlanmamalı");
    }

    /// <summary>Kayıt kalıcı olur ama yanıt kişiye ulaşmaz; aynı formla yeniden göndermek ikinci dosya açmamalı.</summary>
    [Fact]
    public async Task KayitYazildiktanSonraYanitUlasmazsa_YenidenGonderim_IkinciDosyaAcmaz()
    {
        var dosyalar = await DosyalarAsync();
        await using var kopan = Uygulama(new YazdiktanSonraHataVeren());
        var gonderim = Guid.NewGuid();

        (await (dosyalar with { Uygulama = kopan }).EkleDeneAsync(Takip, gonderim))
            .StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var yazilan = (await dosyalar.ListeleAsync()).Should().ContainSingle("denemenin anlamı kaydın yazılmış olmasına bağlı").Which;

        (await KayitAsync(await dosyalar.EkleDeneAsync(Takip, gonderim))).Id.Should().Be(yazilan.Id);
        (await dosyalar.ListeleAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task AyniGonderim_AyniAndaGelirse_TekDosyaAcilir_BaskaIcerikleReddedilir()
    {
        var dosyalar = await DosyalarAsync();
        var gonderim = Guid.NewGuid();

        var kayitlar = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            await KayitAsync(await dosyalar.EkleDeneAsync(Takip, gonderim))));

        var id = kayitlar.Select(k => k.Id).Distinct().Should().ContainSingle().Which;
        var sorun = await SorunAsync(await dosyalar.EkleDeneAsync(Takip with { DebtAmount = 1 }, gonderim));
        (sorun.Status, sorun.Code, sorun.RecordId).Should().Be((409, "already_submitted", id));
        (await dosyalar.ListeleAsync()).Should().ContainSingle().Which.Garnishment.Should().Be(Takip);
    }

    [Fact]
    public async Task AyniGonderim_BaskaPersoneleGelirse_Reddedilir()
    {
        var dosyalar = await DosyalarAsync();
        var gonderim = Guid.NewGuid();
        await KayitAsync(await dosyalar.EkleDeneAsync(Takip, gonderim));
        var komsu = await PersonelEkleAsync(dosyalar);

        var sorun = await SorunAsync(await komsu.EkleDeneAsync(Takip, gonderim));

        (sorun.Status, sorun.Code).Should().Be((409, "already_submitted"));
        (await komsu.ListeleAsync()).Should().BeEmpty();
    }

    /// <summary>Paydası sadeleşmeyen yüzde veritabanı kısıtından da geçer ve aynı okunur.</summary>
    [Fact]
    public async Task SadelesmeyenYuzde_KaydedilirVeAyniOkunur()
    {
        var kayit = await (await OrtakDosyalarAsync()).EkleAsync(Takip with { FileNumber = "yüzde", Rate = "%33,33" });

        kayit.Garnishment.Rate.Should().Be("3333/10000");
    }

    /// <summary>Aynı yazıyı iki kişi ayrı ayrı girer.</summary>
    [Fact]
    public async Task AyniDosya_AyniPersoneleIkinciKezGirilemez()
    {
        var dosyalar = await DosyalarAsync();
        var ayni = Takip with { FileNumber = "2026/90001  esas", DebtAmount = 1 };

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 6).Select(no => dosyalar.EkleDeneAsync(no % 2 == 0 ? Takip : ayni)));

        yanitlar.Should().ContainSingle(y => y.StatusCode == HttpStatusCode.OK);
        var ilk = (await dosyalar.ListeleAsync()).Should().ContainSingle().Which;
        var baska = await dosyalar.EkleAsync(Takip with { Office = "Deneme 4. İcra Dairesi" });
        var sorun = await SorunAsync(await dosyalar.DuzeltAsync(baska, Takip));
        (sorun.Status, sorun.Code, sorun.RecordId).Should().Be((409, "garnishment_exists", ilk.Id));

        await (await PersonelEkleAsync(dosyalar)).EkleAsync(Takip);
    }

    [Fact]
    public async Task IkiKisininDuzeltmesi_BirbiriniEzmez_TekrarEdenAyniDuzeltmeCakismaSayilmaz()
    {
        var dosyalar = await DosyalarAsync();
        var acilan = await dosyalar.EkleAsync(Takip);
        var ilkDuzeltme = Takip with { DebtAmount = 10_000m };

        await KayitAsync(await dosyalar.DuzeltAsync(acilan, ilkDuzeltme));

        var ikinci = await SorunAsync(await dosyalar.DuzeltAsync(acilan, Takip with { Rate = "%10" }));
        (ikinci.Status, ikinci.Code, ikinci.RecordId).Should().Be((409, "record_changed", acilan.Id));
        (await KayitAsync(await dosyalar.DuzeltAsync(acilan, ilkDuzeltme))).Garnishment.Should().Be(ilkDuzeltme);
    }

    /// <summary>İkisi de kaydı aynı sürümde okudu ve aynı anda gönderdi.</summary>
    [Fact]
    public async Task AyniAndaIkiDuzeltme_YalnizBiriYazilir()
    {
        var dosyalar = await DosyalarAsync();
        var acilan = await dosyalar.EkleAsync(Takip);

        var yanitlar = await Task.WhenAll(Enumerable.Range(1, 8).Select(no =>
            dosyalar.DuzeltAsync(acilan, Takip with { DebtAmount = no })));

        yanitlar.Select(y => y.StatusCode).Order().Should().Equal(
            [HttpStatusCode.OK, .. Enumerable.Repeat(HttpStatusCode.Conflict, 7)]);
    }

    /// <summary>Kabul ölçütü: kayda yalnız aynı personelin, geri çekilmemiş icra yazısı bağlanır.</summary>
    [Fact]
    public async Task Yazi_YalnizAyniPersonelinGecerliBelgesineBaglanir()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var dosyalar = await MusavirinFirmasiAsync("A Ltd.", eposta, token);
        var otekiFirma = await MusavirinFirmasiAsync("B Ltd.", eposta, token);
        var yazi = await dosyalar.YaziYukleAsync();
        await otekiFirma.YaziYukleAsync();
        await otekiFirma.YaziYukleAsync();
        var gecersizler = new Dictionary<string, int>
        {
            ["başka personelin"] = await (await PersonelEkleAsync(dosyalar)).YaziYukleAsync(),
            ["başka türden"] = await dosyalar.YaziYukleAsync("health_report"),
            ["geri çekilmiş"] = await dosyalar.YaziYukleAsync(),
            ["olmayan"] = 9_999,
        };
        await dosyalar.YaziyiGeriCekAsync(gecersizler["geri çekilmiş"]);

        foreach (var (neden, belge) in gecersizler)
        {
            await ReddedilirAsync(await dosyalar.EkleDeneAsync(Takip with { DocumentId = belge }), neden);
        }

        var kayit = await dosyalar.EkleAsync(Takip with { DocumentId = yazi });
        kayit.Garnishment.DocumentId.Should().Be(yazi);
        await ReddedilirAsync(
            await dosyalar.DuzeltAsync(kayit, Takip with { DocumentId = gecersizler["başka personelin"] }), "düzeltirken de");
        (await dosyalar.ListeleAsync()).Should().ContainSingle().Which.Garnishment.DocumentId.Should().Be(yazi);
    }

    [Fact]
    public async Task BagliYaziGeriCekilince_KayitYineDuzeltilir_BagKaldirilincaYenidenKurulamaz()
    {
        var dosyalar = await DosyalarAsync();
        var bagli = Takip with { DocumentId = await dosyalar.YaziYukleAsync() };
        var kayit = await dosyalar.EkleAsync(bagli);
        await dosyalar.YaziyiGeriCekAsync(bagli.DocumentId!.Value);

        var duzelen = await KayitAsync(await dosyalar.DuzeltAsync(kayit, bagli with { DebtAmount = 1 }));
        duzelen.Garnishment.DocumentId.Should().Be(bagli.DocumentId);

        var bagsiz = await KayitAsync(await dosyalar.DuzeltAsync(duzelen, Takip));
        await ReddedilirAsync(await dosyalar.DuzeltAsync(bagsiz, bagli), "geri çekilmiş");
    }

    /// <summary>
    /// Bütün düzeyler açık günlükle: başarılı, reddedilen, çakışan ve beklenmedik hatayla biten isteklerin
    /// hiçbirinde borç bilgisi günlüğe, hata yanıtına ya da adrese düşmez.
    /// </summary>
    [Fact]
    public async Task BorcBilgisi_GunluklereVeHataYanitlarinaDusmez()
    {
        var gunluk = new Gunluk();
        var dosyalar = await DosyalarAsync();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s =>
            {
                s.AddSingleton<ILogEventSink>(gunluk);
                s.ConfigureDbContext<TenantDbContext>(o =>
                    o.AddInterceptors(new KomutuDegistiren("UPDATE [Garnishments]", "SELECT 1/0")));
            });
        dosyalar = dosyalar with { Uygulama = uygulama };

        var kayit = await dosyalar.EkleAsync(Takip);
        await dosyalar.ListeleAsync();
        HttpResponseMessage[] hatalar =
        [
            await dosyalar.EkleDeneAsync(Takip),
            await dosyalar.EkleDeneAsync(Takip with { DebtAmount = 48_250.751m, Rate = "9/4", ServedOn = null }),
            await dosyalar.DuzeltAsync(kayit with { Version = [1] }, Takip with { Rate = "1/3" }),
            await dosyalar.DuzeltAsync(kayit, Takip with { Rate = "1/3" }),
        ];

        hatalar.Select(h => (int)h.StatusCode).Should().Equal(409, 400, 409, 500);
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [Garnishments]"), "günlük gerçekten en ayrıntılı düzeyde");
        // Yalnız rakam aranmaz: istek süresinde ve kayıt numaralarında rastgele de çıkabilir.
        string[] gizliler = ["48250.7", "48250,7", "48.250,7", "48,250.7", "2026/90001", "Uydurma Alacak", "Deneme 3"];
        yazilanlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();
    }

    [Fact]
    public async Task GecersizKayit_AlaninAdiylaReddedilir()
    {
        var yanit = await (await OrtakDosyalarAsync()).EkleDeneAsync(new GarnishmentCard { DeductionType = DeductionType.PublicDebt });

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await yanit.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>())!.Errors.Keys.Should().BeEquivalentTo(
            "Garnishment.Office", "Garnishment.FileNumber", "Garnishment.ServedOn", "Garnishment.DebtAmount",
            "Garnishment.Rate", "Garnishment.Status");
    }

    private static async Task ReddedilirAsync(HttpResponseMessage yanit, string neden)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest, neden);
        (await yanit.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>())!.Errors.Keys
            .Should().Equal("Garnishment.DocumentId");
    }

    private static async Task<int> EkleAsync(Dosyalar dosyalar, int no) =>
        (await dosyalar.EkleAsync(Takip with { FileNumber = $"2026/{no}" })).Id;

    private WebApplicationFactory<Program> Uygulama(IInterceptor araci) => fikstur.Kimlik.YeniUygulama(
        servisler: s => s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(araci)));

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<Dosyalar> DosyalarAsync()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        return await PersonelEkleAsync(new Dosyalar(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token, 0));
    }

    private static Dosyalar? _ortak;

    /// <summary>Başka kayıtlardan etkilenmeyen denemeler için; her satıra firma kurmak pahalı.</summary>
    private async Task<Dosyalar> OrtakDosyalarAsync() => _ortak ??= await DosyalarAsync();

    private async Task<Dosyalar> MusavirinFirmasiAsync(string ad, string eposta, string token)
    {
        var firma = await fikstur.KuruluFirmaAsync(ad);
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        return await PersonelEkleAsync(new Dosyalar(fikstur, firma, token, 0));
    }

    /// <summary>Aynı firmada yeni bir personelin dosyaları.</summary>
    private static async Task<Dosyalar> PersonelEkleAsync(Dosyalar dosyalar)
    {
        var kart = new EmployeeCard { FirstName = "Ayşe", LastName = "Yılmaz", HireDate = new DateOnly(2026, 1, 5) };
        var yanit = await dosyalar.GonderAsync(
            HttpMethod.Post, $"/api/firmalar/{dosyalar.Firma.Id}/personel", new { requestId = Guid.NewGuid(), employee = kart });
        return dosyalar with { Personel = (await OkuAsync<EmployeeDto>(yanit)).Id };
    }

    private static Task<GarnishmentDto> KayitAsync(HttpResponseMessage yanit) => OkuAsync<GarnishmentDto>(yanit);

    private static async Task<T> OkuAsync<T>(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<T>(FirmaFiksturu.Json))!;
    }

    private static async Task<Sorun> SorunAsync(HttpResponseMessage yanit) =>
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!;

    private sealed record Sorun(int Status, string Title, string? Code, int? RecordId);

    /// <summary>Bir kişinin, bir firmadaki bir personelin icra dosyalarına istekleri.</summary>
    private sealed record Dosyalar(FirmaFiksturu Fikstur, Tenant Firma, string Token, int Personel)
    {
        public WebApplicationFactory<Program>? Uygulama { get; init; }

        private string Adres => $"/api/firmalar/{Firma.Id}/personel/{Personel}/icra";

        private string Belgeler => $"/api/firmalar/{Firma.Id}/personel/{Personel}/belgeler";

        public Task<HttpResponseMessage> GetirAsync() => GonderAsync(HttpMethod.Get, Adres, null);

        public async Task<List<GarnishmentDto>> ListeleAsync() => await OkuAsync<List<GarnishmentDto>>(await GetirAsync());

        public async Task<GarnishmentDto> EkleAsync(GarnishmentCard kart) => await KayitAsync(await EkleDeneAsync(kart));

        public Task<HttpResponseMessage> EkleDeneAsync(GarnishmentCard kart, Guid? gonderim = null) =>
            GonderAsync(HttpMethod.Post, Adres, new { requestId = gonderim ?? Guid.NewGuid(), garnishment = kart });

        public Task<HttpResponseMessage> DuzeltAsync(GarnishmentDto acilan, GarnishmentCard kart) =>
            GonderAsync(HttpMethod.Put, $"{Adres}/{acilan.Id}", new { version = acilan.Version, garnishment = kart });

        public Task<HttpResponseMessage> SilDeneAsync(GarnishmentDto kayit) =>
            GonderAsync(HttpMethod.Delete, $"{Adres}/{kayit.Id}", null);

        public Task<HttpResponseMessage> SiralaDeneAsync(int[] gorulen, int[] istenen) =>
            GonderAsync(HttpMethod.Put, $"{Adres}/sira", new { seen = gorulen, wanted = istenen });

        public async Task<List<GarnishmentDto>> SiralaAsync(int[] gorulen, int[] istenen) =>
            await OkuAsync<List<GarnishmentDto>>(await SiralaDeneAsync(gorulen, istenen));

        /// <summary>Özlük arşivine uydurma bir belge yükler.</summary>
        public async Task<int> YaziYukleAsync(string tur = GarnishmentCard.LetterDocumentType)
        {
            using var form = new MultipartFormDataContent
            {
                { new StringContent($"{Guid.NewGuid()}"), "requestId" },
                { new StringContent(tur), "type" },
                { new ByteArrayContent("%PDF-1.7 uydurma"u8.ToArray()), "file", "yazi.pdf" },
            };
            return (await OkuAsync<EmployeeDocumentDto>(await GonderAsync(HttpMethod.Post, Belgeler, form))).Id;
        }

        public async Task YaziyiGeriCekAsync(int belge) => await OkuAsync<EmployeeDocumentDto>(
            await GonderAsync(HttpMethod.Post, $"{Belgeler}/{belge}/geri-cek", new { reason = "Yanlış yazı" }));

        public async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string adres, object? govde)
        {
            using var istemci = (Uygulama ?? Fikstur.Kimlik.Uygulama).CreateClient();
            using var istek = new HttpRequestMessage(yontem, adres);
            istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            istek.Content = govde as HttpContent
                ?? (govde is null ? null : JsonContent.Create(govde, options: FirmaFiksturu.Json));
            return await istemci.SendAsync(istek);
        }
    }

    /// <summary>Kayıt kalıcı olduktan hemen sonra istek hata alır.</summary>
    private sealed class YazdiktanSonraHataVeren : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(
            DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Yanıt yolda kayboldu.");
    }
}
