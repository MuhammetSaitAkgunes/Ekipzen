using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Personel;

/// <summary>Personel uçları, gerçek SQL Server ve gerçek erişim kapısıyla. Kişiler ve numaralar uydurmadır.</summary>
public sealed partial class PersonelTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Tc = "11111111110";
    private const string BaskaTc = "22222222220";
    private const string Iban = "TR330006100519786457841326";

    private static readonly EmployeeCard Ayse = new()
    {
        FirstName = "Ayşe",
        LastName = "Yılmaz",
        NationalId = Tc,
        BirthDate = new DateOnly(1990, 5, 17),
        Gender = Gender.Female,
        EducationLevel = EducationLevel.University,
        Phone = "0555 000 00 00",
        Email = "ayse@ornek.test",
        Address = "Deneme Mah. 1. Sok. No: 2, İzmit",
        EmergencyContactName = "Ali Yılmaz",
        EmergencyContactPhone = "+90 555 000 00 01",
        HireDate = new DateOnly(2026, 1, 5),
        JobTitle = "Muhasebe elemanı",
        Department = "Muhasebe",
        OccupationCode = "3313.03",
        ContractType = ContractType.Indefinite,
        WorkType = WorkType.FullTime,
        Iban = Iban,
    };

    /// <summary>Kabul ölçütü: firma yetkilisi de müşavir de personel ekler, düzeltir ve bulur.</summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task Personel_EklenirDuzeltilirBulunur(AccessRole rol)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: rol == AccessRole.CompanyAdmin ? eposta : null);
        if (rol == AccessRole.Advisor)
        {
            await fikstur.MusavirYapAsync(firma.Id, eposta);
        }

        var ofis = new Ofis(fikstur, firma, token);

        var eklenen = await ofis.EkleAsync(Ayse);
        eklenen.Employee.Should().Be(Ayse);
        (await ofis.OkuAsync(eklenen.Id)).Should().BeEquivalentTo(eklenen);

        var duzeltme = Ayse with { LastName = "Yılmaz Demir", Phone = null, NationalId = BaskaTc };
        var duzelen = await KartAsync(await ofis.DuzeltAsync(eklenen, duzeltme));
        duzelen.Employee.Should().Be(duzeltme);
        duzelen.Version.Should().NotEqual(eklenen.Version);

        (await ofis.AraAsync("demir")).Items.Should().ContainSingle().Which.Should().Be(new EmployeeListItemDto(
            eklenen.Id, "Ayşe", "Yılmaz Demir", Ayse.JobTitle, Ayse.Department, Ayse.HireDate!.Value, null, true));
        (await ofis.AraAsync(BaskaTc)).Total.Should().Be(1);
        (await ofis.AraAsync(Tc)).Total.Should().Be(0, "eski numara artık kimsenin değil");
    }

    /// <summary>Kabul ölçütü: öteki firmadan görünmez. Müşavir ikisine de girer, yine de birbirine karışmaz.</summary>
    [Fact]
    public async Task OtekiFirmadan_GorunmezDegistirilemez_AyniKisiOradaDaCalisabilir()
    {
        var (a, b) = await IkiFirmaliOfisAsync();
        var kayit = await a.EkleAsync(Ayse);

        (await b.AraAsync(null)).Total.Should().Be(0);
        (await b.AraAsync(Tc)).Total.Should().Be(0);
        (await b.GetirAsync(kayit.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await b.DuzeltAsync(kayit, Ayse with { FirstName = "Başka" })).StatusCode.Should().Be(HttpStatusCode.NotFound);

        await b.EkleAsync(Ayse);

        (await a.OkuAsync(kayit.Id)).Employee.Should().Be(Ayse);
        (await b.AraAsync(Tc)).Total.Should().Be(1);
        (await OzetAsync(a)).Should().NotEqual(await OzetAsync(b), "özetten iki firmadaki kişinin aynı olduğu anlaşılmamalı");
    }

    [Fact]
    public async Task TcVeIban_VeritabanindaSifreliDurur()
    {
        var ofis = await OfisAsync();
        await ofis.EkleAsync(Ayse);

        var satir = await TestSunucusu.OkuAsync<string>(
            ofis.Firma.DatabaseName, "SELECT (SELECT * FROM Employees CROSS JOIN NationalIdKeys k FOR XML PATH)"
                .Replace("*", "Employees.*, k.ProtectedKey"));

        satir.Should().Contain("Yılmaz", "sorgu satırın tamamını okumalı");
        satir.Should().NotContain(Tc).And.NotContain(Iban).And.NotContain(Iban[4..]);
        (await OzetAsync(ofis)).Should().NotEqual(
            SHA256.HashData(Encoding.ASCII.GetBytes(Tc)), "anahtarsız özet denenerek çözülebilir");
    }

    /// <summary>
    /// Bütün düzeyler açık günlükle: başarılı, reddedilen, çakışan ve beklenmedik hatayla biten isteklerin
    /// hiçbirinde numara günlüğe de hata yanıtına da düşmez.
    /// </summary>
    [Fact]
    public async Task TcVeIban_GunluklereVeHataYanitlarinaDusmez()
    {
        var gunluk = new Gunluk();
        var ofis = await OfisAsync();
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
                    o.AddInterceptors(new KomutuDegistiren("UPDATE [Employees]", "SELECT 1/0")));
            });
        ofis = ofis with { Uygulama = uygulama };

        var kayit = await ofis.EkleAsync(Ayse);
        var ayrilan = await ofis.EkleAsync(Ayse with { NationalId = BaskaTc, TerminationDate = IlkAyrilis });
        await ofis.AraAsync(Tc);
        HttpResponseMessage[] hatalar =
        [
            await ofis.EkleDeneAsync(Ayse),
            await ofis.EkleDeneAsync(Ayse with { NationalId = "11111111111", Iban = "TR330006100519786457841327" }),
            await ofis.AraDeneAsync(new { search = "1111111111" }),
            await ofis.DuzeltAsync(kayit, Ayse with { FirstName = "Bozulan" }),
            await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem with { NationalId = BaskaTc }),
        ];

        hatalar.Select(h => (int)h.StatusCode).Should().Equal(409, 400, 400, 500, 500);
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [Employees]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => y.Contains("1111111111") || y.Contains(BaskaTc[..^1]) || y.Contains(Iban[4..^1])).Should().BeEmpty();
    }

    [Fact]
    public async Task TcAramasi_YalnizTamNumarayla()
    {
        var ofis = await OfisAsync();
        (await ofis.AraAsync(Tc)).Total.Should().Be(0, "firmada hiç personel yokken de çalışmalı");
        await ofis.EkleAsync(Ayse);
        await ofis.EkleAsync(Ayse with { FirstName = "Numarasız", NationalId = null });

        (await ofis.AraAsync("111 111 111 10")).Items.Should().ContainSingle().Which.FirstName.Should().Be("Ayşe");
        (await ofis.AraAsync(BaskaTc)).Total.Should().Be(0);
        foreach (var eksik in new[] { "1111", "1111111111", "111111111100" })
        {
            var yanit = await ofis.AraDeneAsync(new { search = eksik });
            yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await yanit.Content.ReadAsStringAsync()).Should().Contain("11 hanenin tamamını");
        }
    }

    [Theory]
    [InlineData("Işık Kaya", "IŞIK")]
    [InlineData("IŞIK KAYA", "ışık")]
    [InlineData("İnci Şen", "inci")]
    [InlineData("inci şen", "İNCİ ŞEN")]
    [InlineData("Çağrı Öztürk", "ÖZTÜRK")]
    [InlineData("Çağrı Öztürk", "çağ")]
    [InlineData("Ayşe Nur Yılmaz", "yılmaz ayşe")]
    [InlineData("Ayşe Nur Yılmaz", "Ays\u0327e  Nur")]
    public async Task AdAramasi_TurkceHarfleriTanir(string adSoyad, string aranan)
    {
        var ofis = await OrtakOfisAsync();
        var bosluk = adSoyad.LastIndexOf(' ');
        var kayit = await ofis.EkleAsync(Ayse with
        {
            FirstName = adSoyad[..bosluk], LastName = adSoyad[(bosluk + 1)..], NationalId = null,
        });

        (await ofis.AraAsync(aranan)).Items.Should().Contain(p => p.Id == kayit.Id);
        (await ofis.AraAsync(aranan + " %")).Total.Should().Be(0, "joker karakter harfiyle aranır");
        (await ofis.AraAsync(aranan + " Olmayan")).Total.Should().Be(0, "bütün parçalar bulunmalı");
    }

    [Fact]
    public async Task ArananI_NoktaliIleKarismaz()
    {
        var ofis = await OfisAsync();
        await ofis.EkleAsync(Ayse with { FirstName = "Işıl", NationalId = null });

        (await ofis.AraAsync("ışıl")).Total.Should().Be(1);
        (await ofis.AraAsync("işil")).Total.Should().Be(0);
    }

    [Fact]
    public async Task MukerrerTc_Reddedilir_VarOlanKartGosterilir()
    {
        var ofis = await OfisAsync();
        var ilk = await ofis.EkleAsync(Ayse with { TerminationDate = new DateOnly(2026, 6, 30) });
        var ikinci = await ofis.EkleAsync(Ayse with { FirstName = "Mehmet", NationalId = BaskaTc });

        var ekleme = await SorunAsync(await ofis.EkleDeneAsync(Ayse with { FirstName = "Aynı Kişi" }));
        ekleme.Should().Be(new Sorun(
            409, "Bu TC kimlik numarasıyla kayıtlı bir personel var: Ayşe Yılmaz (işten ayrılmış). Geri döndüyse kartını açıp yeniden işe alın.", "national_id_in_use", ilk.Id));

        (await SorunAsync(await ofis.DuzeltAsync(ikinci, Ayse))).RecordId.Should().Be(ilk.Id);
        (await ofis.OkuAsync(ikinci.Id)).Employee.NationalId.Should().Be(BaskaTc);
        (await ofis.AraAsync(null)).Total.Should().Be(2);
    }

    /// <summary>Firmanın ilk iki personeli: ikisi de özet anahtarı üretir, önce yazılan ikisine de geçerli olmalı.</summary>
    [Theory]
    [InlineData("INSERT INTO [NationalIdKeys]")]
    [InlineData("[NationalIdHash] IS NOT NULL")]
    public async Task IlkIkiPersonelAyniAnda_TekOzetAnahtariKullanir(string bekleyenKomut)
    {
        var ofis = await OfisAsync();
        var durak = new Durak();
        await using var yavas = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, bekleyenKomut))));

        var bekleyen = Task.Run(() => (ofis with { Uygulama = yavas }).EkleAsync(Ayse));
        await durak.VarildiAsync();
        await ofis.EkleAsync(Ayse with { NationalId = BaskaTc });
        durak.Birak();
        await bekleyen;

        (await SayAsync(ofis, "NationalIdKeys")).Should().Be(1);
        (await ofis.AraAsync(Tc)).Total.Should().Be(1);
        (await ofis.AraAsync(BaskaTc)).Total.Should().Be(1);
    }

    /// <summary>
    /// Anahtar satırı kaybolursa (elle silme, kısmi geri yükleme) yenisi eski özetleri tutmaz: aynı kişi ikinci kez
    /// kaydedilir, arama da "yok" derdi.
    /// </summary>
    [Fact]
    public async Task OzetAnahtariKaybolursa_YenisiUretilmez_HataVerilir()
    {
        var ofis = await OfisAsync();
        await ofis.EkleAsync(Ayse);
        await TestSunucusu.CalistirAsync(ofis.Firma.DatabaseName, "DELETE NationalIdKeys");

        (await ofis.EkleDeneAsync(Ayse)).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await ofis.AraDeneAsync(new { search = Tc })).StatusCode.Should().Be(HttpStatusCode.InternalServerError);

        (await SayAsync(ofis, "Employees")).Should().Be(1);
        (await SayAsync(ofis, "NationalIdKeys")).Should().Be(0);
        (await ofis.AraAsync("ayşe")).Total.Should().Be(1, "TC'ye dokunmayan işler sürer");
    }

    [Fact]
    public async Task AyniAndaAyniTc_TekKartAcilir()
    {
        var ofis = await OfisAsync();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => ofis.EkleDeneAsync(Ayse)));

        yanitlar.Select(y => y.StatusCode).Order().Should().Equal(
            [HttpStatusCode.OK, .. Enumerable.Repeat(HttpStatusCode.Conflict, 11)]);
        (await SayAsync(ofis, "Employees")).Should().Be(1);
        (await SayAsync(ofis, "NationalIdKeys")).Should().Be(1);
        (await ofis.AraAsync(Tc)).Total.Should().Be(1);
    }

    /// <summary>
    /// 7. adımın bıraktığı açık: kayıt yazılır ama bağlantı koptuğu için kişi hata görür ve yeniden gönderir.
    /// Numarasız personelde de ikinci kart açılmamalı.
    /// </summary>
    [Fact]
    public async Task KayitYazildiktanSonraBaglantiKoparsa_YenidenGonderim_IkinciKartAcmaz()
    {
        var kart = Ayse with { NationalId = null };
        var ofis = await OfisAsync();
        await using var kopan = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KaydettiktenSonraKoparan())));
        var gonderim = Guid.NewGuid();

        (await (ofis with { Uygulama = kopan }).EkleDeneAsync(kart, gonderim))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await SayAsync(ofis, "Employees")).Should().Be(1, "denemenin anlamı kaydın yazılmış olmasına bağlı");

        var tekrar = await KartAsync(await ofis.EkleDeneAsync(kart, gonderim));

        tekrar.Employee.Should().Be(kart);
        (await SayAsync(ofis, "Employees")).Should().Be(1);
    }

    [Fact]
    public async Task AyniGonderim_AyniAndaGelirse_TekKartAcilir()
    {
        var ofis = await OfisAsync();
        var gonderim = Guid.NewGuid();

        var kartlar = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            await KartAsync(await ofis.EkleDeneAsync(Ayse with { NationalId = null }, gonderim))));

        kartlar.Select(k => k.Id).Distinct().Should().ContainSingle();
        (await SayAsync(ofis, "Employees")).Should().Be(1);
    }

    /// <summary>İki istek denetimlerin arasında ya da sonrasında karşılaşır; yalnız biri yazar ve geciken, öncekinin sonucuna göre yanıt almalı.</summary>
    [Theory]
    [InlineData("INSERT INTO [Employees]", true, HttpStatusCode.OK)]
    [InlineData("INSERT INTO [Employees]", false, HttpStatusCode.Conflict)]
    [InlineData("[NationalIdHash] = @", true, HttpStatusCode.OK)]
    [InlineData("[NationalIdHash] = @", false, HttpStatusCode.Conflict)]
    public async Task ArayaGirilirse_IkinciKartAcilmaz_KendiKartiMukerrerSayilmaz(
        string bekleyenKomut, bool ayniGonderim, HttpStatusCode beklenen)
    {
        var ofis = await OfisAsync();
        var gonderim = Guid.NewGuid();
        var durak = new Durak();
        await using var yavas = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, bekleyenKomut))));

        var bekleyen = Task.Run(() => (ofis with { Uygulama = yavas }).EkleDeneAsync(Ayse, gonderim));
        await durak.VarildiAsync();
        await KartAsync(await ofis.EkleDeneAsync(Ayse, ayniGonderim ? gonderim : null));
        durak.Birak();

        (await bekleyen).StatusCode.Should().Be(beklenen);
        (await SayAsync(ofis, "Employees")).Should().Be(1);
    }

    /// <summary>Kişi hatayı görünce formu değiştirip yeniden gönderdi; değişikliği kaydedilmiş sanmamalı.</summary>
    [Fact]
    public async Task AyniGonderim_BaskaIcerikle_Reddedilir_IlkKayitDurur()
    {
        var ofis = await OfisAsync();
        var gonderim = Guid.NewGuid();
        var ilk = await KartAsync(await ofis.EkleDeneAsync(Ayse, gonderim));

        var sorun = await SorunAsync(await ofis.EkleDeneAsync(Ayse with { JobTitle = "Müdür" }, gonderim));

        (sorun.Status, sorun.Code, sorun.RecordId).Should().Be((409, "already_submitted", ilk.Id));
        (await ofis.OkuAsync(ilk.Id)).Employee.JobTitle.Should().Be(Ayse.JobTitle);
        (await SayAsync(ofis, "Employees")).Should().Be(1);
    }

    [Fact]
    public async Task IkiKisininDuzeltmesi_BirbiriniEzmez_TekrarEdenAyniDuzeltmeCakismaSayilmaz()
    {
        var ofis = await OfisAsync();
        var acilan = await ofis.EkleAsync(Ayse);
        var ilkDuzeltme = Ayse with { JobTitle = "Uzman" };
        await KartAsync(await ofis.DuzeltAsync(acilan, ilkDuzeltme));

        var ikinci = await SorunAsync(await ofis.DuzeltAsync(acilan, Ayse with { Department = "Depo" }));
        (ikinci.Status, ikinci.Code, ikinci.RecordId).Should().Be((409, "record_changed", acilan.Id));

        // Yanıtı ulaşmayan düzeltme aynı eski sürümle yeniden gönderilir.
        (await KartAsync(await ofis.DuzeltAsync(acilan, ilkDuzeltme))).Employee.Should().Be(ilkDuzeltme);
    }

    /// <summary>İki istek de kartı aynı sürümde okudu; yazma sırasındaki denetim sonuncuyu durdurmalı.</summary>
    [Fact]
    public async Task AyniAndaIkiDuzeltme_BiriReddedilir()
    {
        var ofis = await OfisAsync();
        var kart = await ofis.EkleAsync(Ayse);
        var durak = new Durak();
        await using var yavas = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, "UPDATE [Employees]"))));

        var bekleyen = Task.Run(() => (ofis with { Uygulama = yavas }).DuzeltAsync(kart, Ayse with { JobTitle = "Yavaş" }));
        await durak.VarildiAsync();
        await KartAsync(await ofis.DuzeltAsync(kart, Ayse with { JobTitle = "Hızlı" }));
        durak.Birak();

        (await SorunAsync(await bekleyen)).Code.Should().Be("record_changed");
        (await ofis.OkuAsync(kart.Id)).Employee.JobTitle.Should().Be("Hızlı");
    }

    [Fact]
    public async Task AyrilanPersonel_SilinmezListedeDurumuylaKalir()
    {
        var ofis = await OfisAsync();
        var ayse = await ofis.EkleAsync(Ayse);
        await ofis.EkleAsync(Ayse with { FirstName = "Zeynep", NationalId = null });
        var ayrilis = new DateOnly(2026, 11, 30);

        await KartAsync(await ofis.DuzeltAsync(ayse, Ayse with { TerminationDate = ayrilis }));

        (await ofis.AraAsync(null)).Items.Select(p => (p.FirstName, p.TerminationDate)).Should().Equal(
            [("Zeynep", null), ("Ayşe", ayrilis)], "çalışanlar önce gelir");
        (await ofis.AraAsync(null, EmploymentStatus.Active)).Items.Select(p => p.FirstName).Should().Equal("Zeynep");
        (await ofis.AraAsync(null, EmploymentStatus.Left)).Items.Select(p => p.FirstName).Should().Equal("Ayşe");
    }

    [Fact]
    public async Task Liste_AdaGoreSiraliVeSayfali()
    {
        var ofis = await OfisAsync();
        string[] adlar = ["Zeki", "Şule", "İdil", "Ilgaz", "Çınar", "Cem", "Ömer"];
        await Task.WhenAll(adlar.Select(ad => ofis.EkleAsync(Ayse with { FirstName = ad, NationalId = null })));

        var ilk = await ofis.AraAsync(null, sayfa: 1, boyut: 4);
        var son = await ofis.AraAsync(null, sayfa: 2, boyut: 4);

        (ilk.Total, ilk.Page, ilk.PageSize).Should().Be((7, 1, 4));
        ilk.Items.Concat(son.Items).Select(p => p.FirstName)
            .Should().Equal("Cem", "Çınar", "Ilgaz", "İdil", "Ömer", "Şule", "Zeki");
        (await ofis.AraDeneAsync(new { pageSize = 101 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Bozuk dosyadan ya da yapıştırılan metinden gelir; Unicode birleştirmesi bunda hata verir.</summary>
    [Fact]
    public async Task OkunamayanKarakter_DogrulamaHatasidir()
    {
        var ofis = await OfisAsync();

        (await ofis.EkleDeneAsync(Ayse with { FirstName = "Ay\uFFFEşe" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ofis.AraDeneAsync(new { search = "ay\uFFFE" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GecersizKart_AlaninAdiylaReddedilir()
    {
        var ofis = await OfisAsync();

        var yanit = await ofis.EkleDeneAsync(Ayse with { FirstName = " ", TerminationDate = new DateOnly(2025, 1, 1) });

        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await yanit.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>())!.Errors.Keys
            .Should().BeEquivalentTo("Employee.FirstName", "Employee.TerminationDate");
        (await SayAsync(ofis, "Employees")).Should().Be(0);
    }

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<Ofis> OfisAsync()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        return new Ofis(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token);
    }

    private static Ofis? _ortak;

    /// <summary>Yalnız okuma sonucu başka kayıtlardan etkilenmeyen denemeler için; her satıra firma kurmak pahalı.</summary>
    private async Task<Ofis> OrtakOfisAsync() => _ortak ??= await OfisAsync();

    private async Task<(Ofis A, Ofis B)> IkiFirmaliOfisAsync()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await fikstur.KuruluFirmaAsync("A Ltd.");
        var b = await fikstur.KuruluFirmaAsync("B Ltd.");
        await fikstur.MusavirYapAsync(a.Id, eposta);
        await fikstur.MusavirYapAsync(b.Id, eposta);
        return (new Ofis(fikstur, a, token), new Ofis(fikstur, b, token));
    }

    private static async Task<EmployeeDto> KartAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<EmployeeDto>(FirmaFiksturu.Json))!;
    }

    private static async Task<Sorun> SorunAsync(HttpResponseMessage yanit) =>
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!;

    private static Task<byte[]> OzetAsync(Ofis ofis) =>
        TestSunucusu.OkuAsync<byte[]>(ofis.Firma.DatabaseName, "SELECT NationalIdHash FROM Employees");

    private static Task<int> SayAsync(Ofis ofis, string tablo) =>
        TestSunucusu.OkuAsync<int>(ofis.Firma.DatabaseName, $"SELECT COUNT(*) FROM {tablo}");

    private sealed record Sorun(int Status, string Title, string? Code, int? RecordId);

    /// <summary>Bir kişinin bir firmadaki personel istekleri.</summary>
    private sealed record Ofis(FirmaFiksturu Fikstur, Tenant Firma, string Token)
    {
        public WebApplicationFactory<Program>? Uygulama { get; init; }

        private string Adres => $"/api/firmalar/{Firma.Id}/personel";

        public async Task<EmployeeDto> EkleAsync(EmployeeCard kart) => await KartAsync(await EkleDeneAsync(kart));

        public Task<HttpResponseMessage> EkleDeneAsync(EmployeeCard kart, Guid? gonderim = null) =>
            GonderAsync(HttpMethod.Post, Adres, new { requestId = gonderim ?? Guid.NewGuid(), employee = kart });

        public Task<HttpResponseMessage> DuzeltAsync(EmployeeDto acilan, EmployeeCard kart, bool tarihYanlisti = false) =>
            GonderAsync(HttpMethod.Put, $"{Adres}/{acilan.Id}", new { version = acilan.Version, employee = kart, datesWereWrong = tarihYanlisti });

        public Task<HttpResponseMessage> YenidenIseAlAsync(EmployeeDto acilan, EmployeeCard kart, Guid? gonderim = null) =>
            GonderAsync(HttpMethod.Post, $"{Adres}/{acilan.Id}/yeniden-ise-al", new
            {
                requestId = gonderim ?? Guid.NewGuid(), version = acilan.Version, employee = kart,
            });

        public Task<HttpResponseMessage> NedeniDuzeltAsync(EmployeeDto acilan, int donem, string? neden) => GonderAsync(
            HttpMethod.Put, $"{Adres}/{acilan.Id}/onceki-donemler/{donem}/ayrilis-nedeni", new { version = acilan.Version, terminationReason = neden });

        public Task<HttpResponseMessage> GetirAsync(int id) => GonderAsync(HttpMethod.Get, $"{Adres}/{id}", null);

        public async Task<EmployeeDto> OkuAsync(int id) => await KartAsync(await GetirAsync(id));

        public Task<HttpResponseMessage> MeslekAraAsync(string sorgu) => GonderAsync(HttpMethod.Get, $"{Adres}/meslekler{sorgu}", null);

        public Task<HttpResponseMessage> AraDeneAsync(object sorgu) => GonderAsync(HttpMethod.Post, $"{Adres}/ara", sorgu);

        public async Task<PagedResult<EmployeeListItemDto>> AraAsync(
            string? aranan, EmploymentStatus? durum = null, int sayfa = 1, int boyut = 25)
        {
            var yanit = await AraDeneAsync(new { search = aranan, status = durum, page = sayfa, pageSize = boyut });
            yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
            return (await yanit.Content.ReadFromJsonAsync<PagedResult<EmployeeListItemDto>>(FirmaFiksturu.Json))!;
        }

        private async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string adres, object? govde)
        {
            using var istemci = (Uygulama ?? Fikstur.Kimlik.Uygulama).CreateClient();
            using var istek = new HttpRequestMessage(yontem, adres);
            istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            istek.Content = govde is null ? null : JsonContent.Create(govde, options: FirmaFiksturu.Json);
            return await istemci.SendAsync(istek);
        }
    }
}
