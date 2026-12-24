using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Access;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>Kişinin girebildiği firmaların listesi ve onları dolaşan tek okuma yolu.</summary>
public sealed class FirmaListesiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Liste = "/api/firmalar";

    /// <summary>Aşamanın bitişi: üç boş veritabanıyla üç firma kurulur, bir müşavir ikisine girer, üçüncüsüne giremez.</summary>
    [Fact]
    public async Task UcFirmadan_YetkiliIkisiGelir_UcuncusuneGirilemez()
    {
        var a = await fikstur.KuruluFirmaAsync("A Ltd.");
        var b = await fikstur.KuruluFirmaAsync("B Ltd.");
        var c = await fikstur.KuruluFirmaAsync("C Ltd.");
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(a.Id, eposta);
        await fikstur.MusavirYapAsync(b.Id, eposta);

        (await ListeAsync(token)).Should().Equal(
            new CompanyListItemDto(a.Id, "A Ltd.", AccessRole.Advisor, Available: true),
            new CompanyListItemDto(b.Id, "B Ltd.", AccessRole.Advisor, Available: true));

        (await FirmaKoduAsync(a.Id, token)).Should().Be(HttpStatusCode.OK);
        (await FirmaKoduAsync(b.Id, token)).Should().Be(HttpStatusCode.OK);
        (await FirmaKoduAsync(c.Id, token)).Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BiriKapaliyken_OtekiYineGelir_NedeniYalnizGunlukteDurur()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var kapali = await fikstur.KuruluFirmaAsync("A Kapalı", eposta);
        var acik = await fikstur.KuruluFirmaAsync("B Açık", eposta);
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<ILogEventSink>(gunluk));
        await TestSunucusu.CalistirAsync(
            "master", $"ALTER DATABASE [{kapali.DatabaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE");
        try
        {
            var yanit = await fikstur.Kimlik.GetirAsync(Liste, token, uygulama);

            (await OkunurluklarAsync(yanit)).Should().Equal((kapali.Id, false), (acik.Id, true));
            (await yanit.Content.ReadAsStringAsync()).Should().NotContain(kapali.DatabaseName);
            gunluk.Olaylar.Should().ContainSingle(o => o.Exception != null)
                .Which.Exception!.GetBaseException().Should().BeOfType<SqlException>();
        }
        finally
        {
            await TestSunucusu.CalistirAsync("master", $"ALTER DATABASE [{kapali.DatabaseName}] SET ONLINE");
        }
    }

    [Theory]
    [InlineData(TenantStatus.Provisioning)]
    [InlineData(TenantStatus.Frozen)]
    public async Task AcikOlmayanFirma_OkunamadiDiyeGorunur(TenantStatus durum)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var kapali = await fikstur.KuruluFirmaAsync("A", eposta);
        var acik = await fikstur.KuruluFirmaAsync("B", eposta);
        await fikstur.DurumYazAsync(kapali.Id, durum);

        (await OkunurluklarAsync(token)).Should().Equal((kapali.Id, false), (acik.Id, true));
    }

    [Fact]
    public async Task DamgasiTutmayanFirma_OkunamadiDiyeGorunur()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var yanlis = await fikstur.KuruluFirmaAsync("A", eposta);
        var acik = await fikstur.KuruluFirmaAsync("B", eposta);
        await TestSunucusu.CalistirAsync(
            yanlis.DatabaseName,
            $"EXEC sys.sp_updateextendedproperty @name = N'Ekipzen.DatabaseStamp', @value = N'{Guid.NewGuid()}'");

        (await OkunurluklarAsync(token)).Should().Equal((yanlis.Id, false), (acik.Id, true));
    }

    /// <summary>Yanıt vermeyen firma listeyi SqlClient'ın 30 saniyelik varsayılanı boyunca bekletmez.</summary>
    [Fact]
    public async Task YanitVermeyenFirma_OtekileriBekletmez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var takilan = await fikstur.KuruluFirmaAsync("A", eposta);
        var acik = await fikstur.KuruluFirmaAsync("B", eposta);
        await using var baglanti = new SqlConnection(TestSunucusu.BaglantiDizesi(takilan.DatabaseName));
        await baglanti.OpenAsync();
        await using var islem = baglanti.BeginTransaction();
        await using (var kilit = new SqlCommand(
            "SELECT COUNT(*) FROM __EFMigrationsHistory WITH (TABLOCKX, HOLDLOCK)", baglanti, islem))
        {
            await kilit.ExecuteScalarAsync();
        }

        var sure = Stopwatch.StartNew();
        (await OkunurluklarAsync(token)).Should().Equal((takilan.Id, false), (acik.Id, true));
        sure.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(15));

        await islem.RollbackAsync();
        (await OkunurluklarAsync(token)).Should().Equal((takilan.Id, true), (acik.Id, true));
    }

    [Fact]
    public async Task KapatilanErisim_ListedeGorunmez_YenidenAcilinca_BirKezGorunur()
    {
        var a = await fikstur.KuruluFirmaAsync("A");
        var b = await fikstur.KuruluFirmaAsync("B");
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(a.Id, eposta);
        await fikstur.MusavirYapAsync(b.Id, eposta);

        await fikstur.KapatAsync(a.Id, eposta);
        (await OkunurluklarAsync(token)).Should().Equal((b.Id, true));

        (await fikstur.ErisimAcAsync(a.Id, eposta, "Advisor", "Yeni Onay Veren", "2026-12-24")).EnsureSuccessStatusCode();
        (await OkunurluklarAsync(token)).Should().Equal((a.Id, true), (b.Id, true));
    }

    /// <summary>Kapı her firmada yeniden sorulur: liste okunurken kapatılan erişim o listede de görünmez.</summary>
    [Fact]
    public async Task ErisimListeOkunurkenKapanirsa_FirmaGorunmez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await fikstur.KuruluFirmaAsync("A", eposta);
        var b = await fikstur.KuruluFirmaAsync("B", eposta);

        var yanit = await FirmalarOkunmadanOnceAsync(token, () => fikstur.KapatAsync(a.Id, eposta));

        (await OkunurluklarAsync(yanit)).Should().Equal((b.Id, true));
    }

    [Fact]
    public async Task OturumListeOkunurkenKapanirsa_ListeGelmez()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        await fikstur.KuruluFirmaAsync(eposta: eposta);
        var oturum = await fikstur.Kimlik.IkiAdimliGirisAsync(eposta);

        var yanit = await FirmalarOkunmadanOnceAsync(oturum.AccessToken, () => CikisYapAsync(oturum.RefreshToken));

        yanit.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AcikErisimiOlmayan_BosListeAlir()
    {
        await fikstur.KuruluFirmaAsync();
        var (_, token) = await GirisYapmisKisiAsync();

        var yanit = await fikstur.Kimlik.GetirAsync(Liste, token);

        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        (await yanit.Content.ReadAsStringAsync()).Should().Be("[]");
    }

    [Fact]
    public async Task OturumYoksaYaDaKapanmissa_401Doner()
    {
        var oturum = await fikstur.Kimlik.IkiAdimliGirisAsync(await fikstur.Kimlik.KisiAsync());
        (await fikstur.Kimlik.GetirAsync(Liste, oturum.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        await CikisYapAsync(oturum.RefreshToken);

        (await fikstur.Kimlik.GetirAsync(Liste, oturum.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fikstur.Kimlik.GetirAsync(Liste, null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Firması olmayan da aynı yanıtı alır: denetim, firmaların okunmasına bağlı değildir.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IkiAdimliGirisiKurmamisHesap_403Alir(bool firmasiVar)
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        if (firmasiVar)
        {
            await fikstur.KuruluFirmaAsync(eposta: eposta);
        }

        var yanit = await fikstur.Kimlik.GetirAsync(Liste, (await fikstur.Kimlik.GirisAsync(eposta)).AccessToken);

        yanit.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await yanit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be("two_factor_setup_required");
    }

    /// <summary>7. adımın ekranı bu biçime göre yazılır; alan adları ve rolün yazılışı değişmemeli.</summary>
    [Fact]
    public async Task Yanit_SozlesilenBicimdedir_VeTurkceSiralidir()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        string[] sirali = ["Çınar", "çiçek", "Dal", "Ilgaz", "İnci", "Oya", "Ömer", "Şule", "Umut", "Zeki"];
        await KapaliFirmalarAsync(eposta, sirali.Reverse());
        var zirve = await fikstur.KuruluFirmaAsync("Zirve");
        await fikstur.MusavirYapAsync(zirve.Id, eposta);

        var liste = (await (await fikstur.Kimlik.GetirAsync(Liste, token)).Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray().ToList();

        liste.Select(f => f.GetProperty("name").GetString()).Should().Equal([.. sirali, "Zirve"]);
        liste[^1].GetRawText().Should().Be(
            $$"""{"id":{{zirve.Id}},"name":"Zirve","role":"Advisor","available":true}""");
        liste[0].GetProperty("role").GetString().Should().Be("CompanyAdmin");
    }

    /// <summary>
    /// Eksik belge ekranı aynı yolu kullanacak: her firma kendi verisini okur, okuması hata veren firma
    /// ötekileri düşürmez, erişimi olmayan firmanın verisi hiç okunmaz.
    /// </summary>
    [Fact]
    public async Task AyniYol_FirmaVerisiniDeOkur_BirininHatasiOtekileriDusurmez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await fikstur.TabloluFirmaAsync(eposta);
        var tablosuz = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var b = await fikstur.TabloluFirmaAsync(eposta);
        var yetkisiz = await fikstur.TabloluFirmaAsync();
        foreach (var firma in new[] { a, b, yetkisiz })
        {
            await TestSunucusu.CalistirAsync(
                firma.DatabaseName, $"INSERT INTO DenemeKaydi (TenantId, Ad) VALUES ({firma.Id}, N'{firma.Id} kaydı')");
        }

        var gunluk = new Gunluk();
        await using var uygulama = fikstur.DenemeUygulamasi(s => s.AddSingleton<ILogEventSink>(gunluk));
        var yanit = await fikstur.Kimlik.GetirAsync("/api/deneme-butun-firmalar", token, uygulama);

        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        (await yanit.Content.ReadFromJsonAsync<List<CompanyReading<List<string>>>>(FirmaFiksturu.Json))!
            .Select(o => (o.Company.Id, o.Available, Kayit: o.Result?.Single()))
            .Should().Equal((a.Id, true, $"{a.Id} kaydı"), (tablosuz.Id, false, null), (b.Id, true, $"{b.Id} kaydı"));
        gunluk.Olaylar.Where(o => o.Properties.TryGetValue("TenantId", out var firma) && firma.ToString() == $"{tablosuz.Id}")
            .Should().ContainSingle(o => o.Exception is SqlException).Which.Level
            .Should().Be(LogEventLevel.Error, "SQL hatası okuma kodundan da gelebilir, kapalı firma uyarılarında kaybolmamalı");
    }

    /// <summary>
    /// Kapı firmaya girerken platform veritabanı hata verirse sorun firmada değildir; bütün firmalar kapalı
    /// görünseydi arıza gizlenirdi. Dördüncü okuma ilk firmanın kapısını, yedincisi firma kaydını okur.
    /// </summary>
    [Theory]
    [InlineData(4)]
    [InlineData(7)]
    public async Task ListeOkunurkenPlatformHataVerirse_FirmalarKapaliGorunmez_500Doner(int bozulanOkuma)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.KuruluFirmaAsync(eposta: eposta);
        var bozan = new SiradakiOkumayiBozan(bozulanOkuma);
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(bozan)));

        (await fikstur.Kimlik.GetirAsync(Liste, token, uygulama))
            .StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await OkunurluklarAsync(await fikstur.Kimlik.GetirAsync(Liste, token, uygulama)))
            .Should().ContainSingle().Which.Available.Should().BeTrue("yalnız bir okuma bozulmuştu");
    }

    /// <summary>Süre yalnız sorguyu değil okumanın tamamını sınırlar.</summary>
    [Fact]
    public async Task OkumasiBitmeyenFirma_OtekileriDusurmez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var takilan = await fikstur.KuruluFirmaAsync("A", eposta);
        var acik = await fikstur.KuruluFirmaAsync("B", eposta);
        await using var uygulama = fikstur.DenemeUygulamasi();

        var yanit = await fikstur.Kimlik.GetirAsync(
            $"/api/deneme-butun-firmalar/takilan/{takilan.Id}", token, uygulama);

        (await yanit.Content.ReadFromJsonAsync<List<CompanyReading<int>>>(FirmaFiksturu.Json))!
            .Select(o => (o.Company.Id, o.Available, o.Result))
            .Should().Equal((takilan.Id, false, 0), (acik.Id, true, acik.Id));
    }

    /// <summary>Koddaki bir hata firmayı kapalı göstermez; gizlenseydi kimse fark etmezdi.</summary>
    [Fact]
    public async Task OkumaKodununHatasi_FirmayiKapaliGostermez_500Doner()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.KuruluFirmaAsync(eposta: eposta);
        await using var uygulama = fikstur.DenemeUygulamasi();

        (await fikstur.Kimlik.GetirAsync("/api/deneme-butun-firmalar/hatali", token, uygulama))
            .StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    /// <summary>Yalnız ad gerektiğinde: kayıtları vardır, veritabanları açılmaz.</summary>
    private async Task KapaliFirmalarAsync(string eposta, IEnumerable<string> adlar)
    {
        await using var platform = fikstur.Kimlik.Veritabani.YeniBaglam();
        var kisi = await platform.Users.SingleAsync(k => k.Email == eposta);
        var firmalar = adlar.Select(ad => new Tenant
        {
            Name = ad,
            DatabaseName = FirmaFiksturu.YeniVeritabaniAdi(),
            DatabaseStamp = Guid.NewGuid(),
            Status = TenantStatus.Frozen,
            CreatedAtUtc = DateTime.UtcNow,
        }).ToList();
        platform.AddRange(firmalar);
        await platform.SaveChangesAsync();
        platform.AddRange(firmalar.Select(f => TenantAccess.ForCompanyAdmin(kisi.Id, f.Id, DateTime.UtcNow)));
        await platform.SaveChangesAsync();
    }

    /// <summary>İsteği, erişim listesi okunduktan sonra ve ilk firmanın kapısından önce bekletip araya girer.</summary>
    private async Task<HttpResponseMessage> FirmalarOkunmadanOnceAsync(string token, Func<Task> arada)
    {
        // Listeden önceki üç okuma: iki adımlı giriş, oturum, erişimler. Dördüncüsü ilk firmanın kapısıdır.
        // Araya giren kapsamlar arasında ortaktır, yoksa her kapsam kendi sayısını tutardı.
        var durak = new Durak();
        var bekleten = new SiradakiOkumayiBekleten(durak, 4);
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(bekleten)));

        var istek = Task.Run(() => fikstur.Kimlik.GetirAsync(Liste, token, uygulama));
        await durak.VarildiAsync();
        await arada();
        durak.Birak();
        return await istek;
    }

    private Task<HttpResponseMessage> CikisYapAsync(string yenilemeTokeni) =>
        fikstur.Kimlik.GonderAsync("/api/auth/logout", new { refreshToken = yenilemeTokeni });

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<HttpStatusCode> FirmaKoduAsync(int firma, string token) =>
        (await fikstur.Kimlik.GetirAsync($"{Liste}/{firma}", token)).StatusCode;

    private async Task<List<(int Id, bool Available)>> OkunurluklarAsync(string token) =>
        await OkunurluklarAsync(await fikstur.Kimlik.GetirAsync(Liste, token));

    private static async Task<List<(int Id, bool Available)>> OkunurluklarAsync(HttpResponseMessage yanit) =>
        (await OkuAsync(yanit)).Select(f => (f.Id, f.Available)).ToList();

    private async Task<List<CompanyListItemDto>> ListeAsync(string token) =>
        await OkuAsync(await fikstur.Kimlik.GetirAsync(Liste, token));

    private static async Task<List<CompanyListItemDto>> OkuAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await yanit.Content.ReadFromJsonAsync<List<CompanyListItemDto>>(FirmaFiksturu.Json))!;
    }
}
