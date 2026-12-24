using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Features.Tenancy;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>
/// Kurulu firmaların tablolarını yeni sürüme taşıma. İstek platformdaki bütün firmaları dolaştığı için
/// her test kendi platform veritabanıyla çalışır.
/// </summary>
public sealed class TabloGuncellemeTests : IAsyncLifetime
{
    private const string Adres = "/api/operator/firmalar/tablolar/guncelle";
    private const string DamgaDegistir = "EXEC sys.sp_updateextendedproperty N'Ekipzen.DatabaseStamp', N'baska-firma'";
    private const string DamgaSil = "EXEC sys.sp_dropextendedproperty N'Ekipzen.DatabaseStamp'";

    private readonly FirmaFiksturu _fikstur = new();

    public Task InitializeAsync() => _fikstur.InitializeAsync();

    public Task DisposeAsync() => _fikstur.DisposeAsync();

    /// <summary>Kabul ölçütü: eski sürümdeki kurulu firma taşınır, verisi durur ve firma açılır.</summary>
    [Fact]
    public async Task EskiSurumdekiFirma_Tasinir_VerisiDurur_VeAcilir()
    {
        var eposta = await _fikstur.Kimlik.KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: eposta);
        var token = (await _fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
        await using var eski = Surum<TabloluSurum>();
        await using var yeni = Surum<NotluSurum>();
        await GuncelleAsync(eski);
        (await EkleAsync(eski, firma, token, "eski kayıt")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await EkleAsync(yeni, firma, token, "arada yazılan"))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, "taşınana kadar kimse yazamamalı");
        var sonuc = await GuncelleAsync(yeni);

        sonuc.Completed.Should().BeTrue();
        sonuc.Companies.Should().ContainSingle().Which.Should().BeEquivalentTo(new TenantUpgradeDto(
            firma.Id, firma.Name, TenantUpgradeOutcome.Upgraded, [NotSutunu.Id], Reason: null));
        (await KayitlarAsync(yeni, firma, token)).Should().Equal("eski kayıt");
        (await TestSunucusu.OkuAsync<string>(firma.DatabaseName, "SELECT Aciklama FROM DenemeKaydi")).Should().Be("yok");
        (await EkleAsync(yeni, firma, token, "yeni kayıt")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await GuncelleAsync(yeni)).Companies.Single().Should().BeEquivalentTo(
            new { Outcome = TenantUpgradeOutcome.AlreadyCurrent, AppliedMigrations = Array.Empty<string>() });
        (await KayitlarAsync(yeni, firma, token)).Should().Equal("eski kayıt", "yeni kayıt");
    }

    [Fact]
    public async Task BirFirmadakiHata_OtekileriDurdurmaz_DuzelinceYalnizKalanTasinir()
    {
        var a = await _fikstur.KuruluFirmaAsync("A");
        var takilan = await _fikstur.KuruluFirmaAsync("B Takılan");
        var kapali = await _fikstur.KuruluFirmaAsync("C Kapalı");
        var d = await _fikstur.KuruluFirmaAsync("D");
        await TestSunucusu.CalistirAsync(takilan.DatabaseName, "CREATE TABLE DenemeKaydi (Id int NOT NULL)");
        await TestSunucusu.CalistirAsync(
            "master", $"ALTER DATABASE [{kapali.DatabaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE");
        var gunluk = new Gunluk();
        await using var yeni = Surum<TabloluSurum>(s => s.AddSingleton<ILogEventSink>(gunluk));

        var sonuc = await GuncelleAsync(yeni);
        await TestSunucusu.CalistirAsync("master", $"ALTER DATABASE [{kapali.DatabaseName}] SET ONLINE");

        sonuc.Completed.Should().BeFalse();
        sonuc.Companies.Select(f => (f.Id, f.Outcome)).Should().Equal(
            (a.Id, TenantUpgradeOutcome.Upgraded),
            (takilan.Id, TenantUpgradeOutcome.Failed),
            (kapali.Id, TenantUpgradeOutcome.Failed),
            (d.Id, TenantUpgradeOutcome.Upgraded));
        sonuc.Companies[1].Reason.Should().StartWith("SQL hatası 2714.");
        sonuc.Companies[2].Reason.Should().StartWith("SQL hatası 4060.");
        gunluk.Olaylar.Count(o => o.Level == LogEventLevel.Error && o.Properties.ContainsKey("TenantId"))
            .Should().Be(2, "yanıtta olmayan ayrıntı günlükte durmalı");
        await AcilirAsync(yeni, a);
        await AcilirAsync(yeni, d);
        await AcilmazAsync(yeni, takilan, "*gerisinde*");

        await TestSunucusu.CalistirAsync(takilan.DatabaseName, "DROP TABLE DenemeKaydi");
        sonuc = await GuncelleAsync(yeni);

        sonuc.Completed.Should().BeTrue();
        sonuc.Companies.Select(f => f.Outcome).Should().Equal(
            TenantUpgradeOutcome.AlreadyCurrent,
            TenantUpgradeOutcome.Upgraded,
            TenantUpgradeOutcome.Upgraded,
            TenantUpgradeOutcome.AlreadyCurrent);
        await AcilirAsync(yeni, takilan);
    }

    /// <summary>
    /// İki migration'dan ikincisi yarısında hata verir: yarım kalan iz bırakmaz, düzeltilmiş sürüm
    /// kaldığı yerden sürer.
    /// </summary>
    [Fact]
    public async Task YaridaKalanTasima_IzBirakmaz_YenidenCalisincaSurer()
    {
        var firma = await _fikstur.KuruluFirmaAsync();
        await using (var eski = Surum<TabloluSurum>())
        {
            await GuncelleAsync(eski);
        }

        await TestSunucusu.CalistirAsync(
            firma.DatabaseName,
            $"INSERT INTO DenemeKaydi (TenantId, Ad) VALUES ({firma.Id}, N'gizli değer'), ({firma.Id}, N'gizli değer')");

        await using (var hatali = Surum<HataliSurum>())
        {
            var yanit = await _fikstur.OperatorAsync(Adres, new { }, uygulama: hatali);

            (await OkuAsync(yanit)).Companies.Single().Reason.Should().StartWith("SQL hatası 1505.");
            (await yanit.Content.ReadAsStringAsync()).Should().NotContain("gizli", "SQL hatası satırdaki değeri yazar");
            await AcilmazAsync(hatali, firma, "*gerisinde*");
        }

        (await SayAsync(firma, "sys.tables WHERE name = N'YarimKalan'")).Should().Be(0);
        await using var duzeltilmis = Surum<NotluSurum>();
        (await GuncelleAsync(duzeltilmis)).Companies.Single().AppliedMigrations.Should().Equal(NotSutunu.Id);
        (await SayAsync(firma, "DenemeKaydi WHERE Aciklama = N'yok'")).Should().Be(2);
        await AcilirAsync(duzeltilmis, firma);
    }

    /// <summary>
    /// Birden çok sürüm atlayan firmada ilk migration tamamlanıp ikincisi hata verebilir. Kesilen bağlantı,
    /// veritabanı için uygulamanın o anda kapanmasıyla aynı şeydir.
    /// </summary>
    [Theory]
    [InlineData("THROW 50000, N'İndeks kurulamadı.', 1;")]
    [InlineData("RAISERROR(N'Bağlantı kesildi.', 20, 1) WITH LOG")]
    public async Task IkinciMigrationdaKesilenTasima_DuzeltilmisSurumleTamamlanir(string kesinti)
    {
        var firma = await _fikstur.KuruluFirmaAsync();
        await using (var hatali = Surum<HataliSurum>(s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuDegistiren("IX_DenemeKaydi_Ad", kesinti)))))
        {
            (await GuncelleAsync(hatali)).Completed.Should().BeFalse();
        }

        (await SayAsync(firma, "sys.tables WHERE name = N'YarimKalan'")).Should().Be(0);
        await using var duzeltilmis = Surum<NotluSurum>();
        (await GuncelleAsync(duzeltilmis)).Completed.Should().BeTrue();

        await AcilirAsync(duzeltilmis, firma);
        (await SayAsync(firma, "sys.columns WHERE name = N'Aciklama'")).Should().Be(1);
        (await SayAsync(firma, "__EFMigrationsHistory")).Should().Be(3);
    }

    [Fact]
    public async Task AyniAndaIkinciTasima_ArayaGiremez_IlkiniBozmaz()
    {
        var firma = await _fikstur.KuruluFirmaAsync();
        var durak = new Durak();
        await using var yavas = Surum<TabloluSurum>(s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, "CREATE TABLE DenemeKaydi"))));
        await using var ikinci = Surum<TabloluSurum>();

        var ilk = Task.Run(() => GuncelleAsync(yavas));
        await durak.VarildiAsync();
        var araya = await GuncelleAsync(ikinci);
        durak.Birak();

        araya.Completed.Should().BeFalse();
        araya.Companies.Single().Reason.Should().Contain("şu an sürüyor");
        (await ilk).Companies.Single().Outcome.Should().Be(TenantUpgradeOutcome.Upgraded);
        (await GuncelleAsync(ikinci)).Companies.Single().Outcome.Should().Be(TenantUpgradeOutcome.AlreadyCurrent);
        await AcilirAsync(ikinci, firma);
    }

    [Theory]
    [InlineData(DamgaDegistir)]
    [InlineData(DamgaSil)]
    public async Task DamgasiTutmayanVeritabanina_Dokunulmaz(string boz)
    {
        var firma = await _fikstur.KuruluFirmaAsync();
        await TestSunucusu.CalistirAsync(firma.DatabaseName, boz);
        await using var yeni = Surum<TabloluSurum>();

        var sonuc = await GuncelleAsync(yeni);

        sonuc.Completed.Should().BeFalse();
        sonuc.Companies.Single().Reason.Should().Contain("damgası bu firmanın değil");
        await DokunulmamisAsync(firma);
    }

    /// <summary>Yarım kurulum kendi isteğiyle, bakımdaki firma yeniden açılınca bu istekle tamamlanır.</summary>
    [Theory]
    [InlineData(TenantStatus.Provisioning)]
    [InlineData(TenantStatus.Frozen)]
    public async Task AcikOlmayanFirma_Atlanir_Dokunulmaz(TenantStatus durum)
    {
        var firma = await _fikstur.KuruluFirmaAsync();
        await _fikstur.DurumYazAsync(firma.Id, durum);
        await using var yeni = Surum<TabloluSurum>();

        var sonuc = await GuncelleAsync(yeni);

        sonuc.Companies.Single().Should().Match<TenantUpgradeDto>(f =>
            f.Outcome == TenantUpgradeOutcome.Skipped && f.Reason!.Contains(durum.ToString()));
        await DokunulmamisAsync(firma);
    }

    /// <summary>Operatörün bağlantısı koparsa başlanan firma tamamlanır, sıradakine başlanmaz.</summary>
    [Fact]
    public async Task IstekBirakilirsa_BaslananFirmaTamamlanir_SiradakineBaslanmaz()
    {
        var baslanan = await _fikstur.KuruluFirmaAsync("A");
        var siradaki = await _fikstur.KuruluFirmaAsync("B");
        var durak = new Durak();
        var gunluk = new Gunluk();
        await using var yeni = Surum<TabloluSurum>(s =>
        {
            s.AddSingleton<ILogEventSink>(gunluk);
            s.ConfigureDbContext<TenantDbContext>(o =>
                o.AddInterceptors(new KomutuBekleten(durak, "CREATE TABLE DenemeKaydi")));
        });
        using var istemci = yeni.CreateClient();
        istemci.DefaultRequestHeaders.Add("X-Operator-Key", KimlikFiksturu.OperatorAnahtari);
        using var birak = new CancellationTokenSource();

        var istek = Task.Run(() => istemci.PostAsJsonAsync(Adres, new { }, birak.Token));
        await durak.VarildiAsync();
        await birak.CancelAsync();
        durak.Birak();
        await istek.Awaiting(i => i).Should().ThrowAsync<OperationCanceledException>();

        await KimlikFiksturu.OlanaKadarAsync(() => gunluk.Olaylar.Any(o =>
            o.Properties.ContainsKey("Elapsed") && o.Properties["RequestPath"].ToString() == $"\"{Adres}\""));
        await AcilirAsync(yeni, baslanan);
        await DokunulmamisAsync(siradaki);
    }

    [Fact]
    public async Task OperatorAnahtariOlmadan_Calismaz()
    {
        var oturum = await _fikstur.Kimlik.IkiAdimliGirisAsync(await _fikstur.Kimlik.KisiAsync());

        (await _fikstur.OperatorAsync(Adres, new { }, anahtar: null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _fikstur.Kimlik.GonderAsync(Adres, new { }, oturum.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Üretimin bir sonraki sürümü yerine geçen uygulama; aynı platforma bağlanır.</summary>
    private WebApplicationFactory<Program> Surum<TSurum>(Action<IServiceCollection>? servisler = null)
        where TSurum : DenemeSurumu =>
        _fikstur.DenemeUygulamasi(s =>
        {
            // Deneme tablosu üretimin model kaydında yok; EF bunu eksik migration sayar.
            s.ConfigureDbContext<TenantDbContext>(o => o
                .ReplaceService<IMigrationsAssembly, TSurum>()
                .ConfigureWarnings(u => u.Ignore(RelationalEventId.PendingModelChangesWarning)));
            servisler?.Invoke(s);
        });

    private async Task<UpgradeTenantsResult> GuncelleAsync(WebApplicationFactory<Program> uygulama) =>
        await OkuAsync(await _fikstur.OperatorAsync(Adres, new { }, uygulama: uygulama));

    private static async Task<UpgradeTenantsResult> OkuAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<UpgradeTenantsResult>(FirmaFiksturu.Json))!;
    }

    private Task<HttpResponseMessage> EkleAsync(
        WebApplicationFactory<Program> uygulama, Tenant firma, string token, string ad) =>
        _fikstur.Kimlik.GonderAsync($"/api/firmalar/{firma.Id}/deneme", ad, token, uygulama);

    private async Task<List<string>> KayitlarAsync(WebApplicationFactory<Program> uygulama, Tenant firma, string token) =>
        (await (await _fikstur.Kimlik.GetirAsync($"/api/firmalar/{firma.Id}/deneme", token, uygulama))
            .Content.ReadFromJsonAsync<List<string>>())!;

    private static async Task AcilirAsync(WebApplicationFactory<Program> uygulama, Tenant firma)
    {
        await using var kapsam = await AcAsync(uygulama, firma);
        await kapsam.ServiceProvider.GetRequiredService<TenantDbContext>().Set<DenemeKaydi>().CountAsync();
    }

    private static async Task AcilmazAsync(WebApplicationFactory<Program> uygulama, Tenant firma, string neden) =>
        await FluentActions.Awaiting(() => AcAsync(uygulama, firma))
            .Should().ThrowAsync<TenantUnavailableException>().WithMessage(neden);

    private static Task<AsyncServiceScope> AcAsync(WebApplicationFactory<Program> uygulama, Tenant firma) =>
        uygulama.Services.GetRequiredService<TenantScopeFactory>().OpenAsync(firma.Id, CancellationToken.None);

    private static async Task DokunulmamisAsync(Tenant firma)
    {
        (await SayAsync(firma, "sys.tables WHERE name = N'DenemeKaydi'")).Should().Be(0);
        (await SayAsync(firma, "__EFMigrationsHistory")).Should().Be(1);
    }

    private static Task<int> SayAsync(Tenant firma, string kaynak) =>
        TestSunucusu.OkuAsync<int>(firma.DatabaseName, $"SELECT COUNT(*) FROM {kaynak}");
}
