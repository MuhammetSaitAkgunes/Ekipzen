using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Common.Email;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using FluentValidation;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Firma;

public sealed class KurulumTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string DamgaSil = "EXEC sys.sp_dropextendedproperty N'Ekipzen.DatabaseStamp';";

    /// <summary>Migration'ların açtığı bütün tablolar; yeni tablo için değişmez.</summary>
    private const string UrunTablolariniSil =
        """
        DECLARE @sil nvarchar(max) = N'';
        SELECT @sil += N'ALTER TABLE ' + QUOTENAME(OBJECT_NAME(parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(name) + N';'
        FROM sys.foreign_keys;
        SELECT @sil += N'DROP TABLE ' + QUOTENAME(name) + N';' FROM sys.tables WHERE name <> N'__EFMigrationsHistory';
        EXEC sys.sp_executesql @sil;
        """;

    private const string TablolariSil = UrunTablolariniSil + "DROP TABLE __EFMigrationsHistory;";

    [Fact]
    public async Task BosVeritabani_Kurulur_FirmaAcilir_VeYetkiliDavetleGirer()
    {
        var veritabani = await fikstur.BosVeritabaniAsync();
        var eposta = KimlikFiksturu.YeniEposta();

        var yanit = await fikstur.KurAsync(veritabani, eposta: eposta);

        yanit.StatusCode.Should().Be(HttpStatusCode.Created);
        var sonuc = await FirmaFiksturu.OkuAsync(yanit);
        sonuc.InvitationSent.Should().BeTrue();
        (await fikstur.KayitAsync(veritabani)).Should().Match<Tenant>(t =>
            t.Id == sonuc.TenantId && t.Status == TenantStatus.Active && t.Name == FirmaFiksturu.FirmaAdi);

        fikstur.Kimlik.Epostalar(eposta).Single().Body.Should().Contain(FirmaFiksturu.FirmaAdi);
        (await fikstur.Kimlik.GonderAsync("/api/auth/accept-invite", new
        {
            email = eposta,
            token = fikstur.Kimlik.DavetTokeni(eposta),
            password = KimlikFiksturu.Parola,
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var kisi = (await fikstur.Kimlik.GirisAsync(eposta)).User.Id;
        (await fikstur.ErisimlerAsync(sonuc.TenantId)).Should().ContainSingle()
            .Which.Should().Match<TenantAccess>(e =>
                e.UserId == kisi && e.Role == AccessRole.CompanyAdmin && e.RevokedAtUtc == null);
    }

    [Fact]
    public async Task HesabiOlanYetkili_YeniDavetAlmadan_IkinciFirmayaErisir()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();

        var sonuc = await FirmaFiksturu.OkuAsync(
            await fikstur.KurAsync(await fikstur.BosVeritabaniAsync(), eposta: eposta));

        sonuc.InvitationSent.Should().BeFalse();
        (await fikstur.ErisimlerAsync(sonuc.TenantId)).Should().ContainSingle();
    }

    [Fact]
    public async Task OlmayanVeritabani_Reddedilir_Olusturulmaz_KayitBirakmaz()
    {
        var veritabani = FirmaFiksturu.YeniVeritabaniAdi();

        await ReddedilirAsync(await fikstur.KurAsync(veritabani), "*yok ya da*yetki*");

        (await TestSunucusu.OkuAsync<int>("master", $"SELECT COUNT(*) FROM sys.databases WHERE name = N'{veritabani}'"))
            .Should().Be(0, "uygulama veritabanı oluşturmaz");
        (await fikstur.KayitAsync(veritabani)).Should().BeNull();

        // Panelden açıldıktan hemen sonra aynı istek geçer; eski bağlantı hatası saklanmaz.
        await TestSunucusu.AcAsync(veritabani);
        (await fikstur.KurAsync(veritabani)).StatusCode.Should().Be(HttpStatusCode.Created);
        await TestSunucusu.SilAsync(veritabani);
    }

    [Theory]
    [InlineData("CREATE TABLE Musteri (Id int NOT NULL)")]
    [InlineData("CREATE VIEW Ozet AS SELECT 1 AS Deger")]
    [InlineData("CREATE PROCEDURE Rapor AS SELECT 1")]
    public async Task DoluVeritabani_Reddedilir_Dokunulmaz_KayitBirakmaz(string icerik)
    {
        var veritabani = await fikstur.BosVeritabaniAsync();
        await TestSunucusu.CalistirAsync(veritabani, icerik);

        await ReddedilirAsync(await fikstur.KurAsync(veritabani), "*boş değil*");

        (await NesneSayisiAsync(veritabani)).Should().Be(1);
        (await DamgaAsync(veritabani)).Should().BeNull();
        (await fikstur.KayitAsync(veritabani)).Should().BeNull();
    }

    [Fact]
    public async Task PlatformVeritabani_FirmaVeritabaniOlamaz() =>
        await ReddedilirAsync(await fikstur.KurAsync(fikstur.Kimlik.Veritabani.Ad), "*boş değil*");

    [Fact]
    public async Task YanlisHarmanlama_Reddedilir()
    {
        var veritabani = await fikstur.BosVeritabaniAsync("Latin1_General_CI_AS");

        await ReddedilirAsync(await fikstur.KurAsync(veritabani), "*Turkish_CI_AS*Latin1_General_CI_AS*");
        (await fikstur.KayitAsync(veritabani)).Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("master")]
    [InlineData("TempDB")]
    [InlineData("Ekipzen];DROP")]
    [InlineData("Ekipzen_deneme\n")]
    public async Task GecersizVeritabaniAdi_Reddedilir(string ad) =>
        (await fikstur.KurAsync(ad)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Theory]
    [InlineData(FirmaFiksturu.FirmaAdi)]
    [InlineData("Başka A.Ş.")]
    public async Task KuruluFirmaninVeritabani_YenidenKurulamaz(string firmaAdi)
    {
        var firma = await fikstur.KuruluFirmaAsync();

        // Aynı veritabanı büyük harfle de aynıdır.
        var yanit = await fikstur.KurAsync(firma.DatabaseName.ToUpperInvariant(), firmaAdi);

        await CakisirAsync(yanit, "*zaten*bağlı*");
        (await fikstur.ErisimlerAsync(firma.Id)).Should().ContainSingle();
    }

    [Fact]
    public async Task BaskaFirmaninYarimKurulumu_Surdurulemez()
    {
        var veritabani = await YarimKurulumAsync();

        await CakisirAsync(await fikstur.KurAsync(veritabani, "Başka A.Ş."), "*yarım kurulumu*");

        (await fikstur.KayitAsync(veritabani))!.Status.Should().Be(TenantStatus.Provisioning);
    }

    /// <summary>Platform kaydı silinmiş ya da başka bir platformdan kalmış firma veritabanı; numara tutsa bile.</summary>
    [Fact]
    public async Task KaydiOlmayanFirmaVeritabani_Reddedilir()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        await TestSunucusu.CalistirAsync(
            fikstur.Kimlik.Veritabani.Ad,
            $"DELETE TenantAccesses WHERE TenantId = {firma.Id}; DELETE Tenants WHERE Id = {firma.Id}");

        await ReddedilirAsync(await fikstur.KurAsync(firma.DatabaseName), "*başka bir firmaya ait*");

        (await DamgaAsync(firma.DatabaseName)).Should().Be(firma.DatabaseStamp.ToString());
    }

    [Theory]
    [InlineData("kayıt yazıldı", DamgaSil + TablolariSil)]
    [InlineData("damga yazıldı", TablolariSil)]
    [InlineData("tablolar yarım", UrunTablolariniSil + "DELETE __EFMigrationsHistory;")]
    [InlineData("davet gitmedi", "SELECT 1;")]
    public async Task YarimKurulum_AyniIstekleSurer(string kesilenAn, string geriAl)
    {
        var eposta = KimlikFiksturu.YeniEposta();
        var veritabani = await YarimKurulumAsync(eposta);
        var yarim = (await fikstur.KayitAsync(veritabani))!;
        await TestSunucusu.CalistirAsync(veritabani, geriAl);

        var sonuc = await FirmaFiksturu.OkuAsync(await fikstur.KurAsync(veritabani, eposta: eposta));

        sonuc.TenantId.Should().Be(yarim.Id, $"\"{kesilenAn}\" anında kesilen kurulum yeni firma açmamalı");
        sonuc.InvitationSent.Should().BeTrue();
        (await fikstur.KayitAsync(veritabani))!.Status.Should().Be(TenantStatus.Active);
        (await DamgaAsync(veritabani)).Should().Be(yarim.DatabaseStamp.ToString());
        (await fikstur.ErisimlerAsync(yarim.Id)).Should().ContainSingle();
        await using var kapsam = await FirmaKapsami(yarim.Id);
    }

    [Fact]
    public async Task YarimKurulum_ArayaBaskaIcerikGirmisse_Surmez()
    {
        var veritabani = await YarimKurulumAsync();
        await TestSunucusu.CalistirAsync(veritabani, DamgaSil + "CREATE TABLE Musteri (Id int NOT NULL)");

        await ReddedilirAsync(await fikstur.KurAsync(veritabani), "*boş değil*");
    }

    [Fact]
    public async Task AyniAndaIkinciKurulum_ArayaGiremez()
    {
        var veritabani = await fikstur.BosVeritabaniAsync();
        var eposta = KimlikFiksturu.YeniEposta();
        var bekleyen = new BekleyenEposta();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<IEmailSender>(bekleyen));

        var ilk = Task.Run(() => fikstur.KurAsync(veritabani, eposta: eposta, uygulama: uygulama));
        await bekleyen.Geldi.Task.WaitAsync(TimeSpan.FromSeconds(30));
        var ikinci = await fikstur.KurAsync(veritabani.ToUpperInvariant(), eposta: eposta);
        bekleyen.Birak.SetResult();

        await CakisirAsync(ikinci, "*şu an sürüyor*");
        (await ilk).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    /// <summary>Yetkisi eksik kullanıcı nesneleri göremez; dolu veritabanını boş sanmamalı.</summary>
    [Fact]
    public async Task SqlKullanicisininYetkisiEksikse_DoluVeritabaniBosSanilmaz()
    {
        var veritabani = await fikstur.BosVeritabaniAsync();
        var kullanici = $"ekipzen_test_{Guid.NewGuid():N}";
        var parola = $"P-{Guid.NewGuid()}";
        await TestSunucusu.CalistirAsync("master", $"CREATE LOGIN [{kullanici}] WITH PASSWORD = N'{parola}'");
        try
        {
            await TestSunucusu.CalistirAsync(
                veritabani, $"CREATE TABLE Musteri (Id int NOT NULL); CREATE USER [{kullanici}] FOR LOGIN [{kullanici}]");
            var baglanti = new SqlConnectionStringBuilder(TestSunucusu.BaglantiDizesi("master"))
            {
                IntegratedSecurity = false,
                UserID = kullanici,
                Password = parola,
            };
            var ayar = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PlatformConnection"] = baglanti.ConnectionString,
            }).Build();

            var dogrula = () => new TenantDatabase(
                new TenantConnectionStrings(ayar),
                fikstur.Kimlik.Uygulama.Services.GetRequiredService<IServiceScopeFactory>()).EnsureUsableAsync(
                new Tenant
                {
                    Name = "Deneme",
                    DatabaseName = veritabani,
                    DatabaseStamp = Guid.NewGuid(),
                    CreatedAtUtc = DateTime.UtcNow,
                },
                CancellationToken.None);

            await dogrula.Should().ThrowAsync<ValidationException>().WithMessage("*db_owner*");
        }
        finally
        {
            await TestSunucusu.CalistirAsync("master", $"DROP LOGIN [{kullanici}]");
        }
    }

    /// <summary>Veritabanının sahibi kurulum sürerken değişmişse davet gitmeden durulur.</summary>
    [Fact]
    public async Task DogrulamadanSonraBaskasininDamgasiYazilirsa_DavetGitmez_FirmaAcilmaz()
    {
        var veritabani = await fikstur.BosVeritabaniAsync();
        var eposta = KimlikFiksturu.YeniEposta();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(new AradaDamgaYazan(veritabani))));

        (await fikstur.KurAsync(veritabani, eposta: eposta, uygulama: uygulama))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        fikstur.Kimlik.Epostalar(eposta).Should().BeEmpty();
        var kayit = (await fikstur.KayitAsync(veritabani))!;
        kayit.Status.Should().Be(TenantStatus.Provisioning);
        (await fikstur.ErisimlerAsync(kayit.Id)).Should().BeEmpty();
        await ReddedilirAsync(await fikstur.KurAsync(veritabani, eposta: eposta), "*başka bir firmaya ait*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("yanlis-anahtar-yanlis-anahtar-yanlis")]
    public async Task OperatorAnahtariOlmadan_Kurulamaz(string? anahtar) =>
        (await fikstur.KurAsync("Ekipzen_deneme", anahtar: anahtar)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task KullaniciOturumu_FirmaKuramaz()
    {
        var oturum = await fikstur.Kimlik.GirisAsync(await fikstur.Kimlik.KisiAsync());

        (await fikstur.Kimlik.GonderAsync("/api/operator/firmalar", new { }, oturum.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("")]
    [InlineData(KimlikFiksturu.OperatorAnahtari)]
    public async Task AnahtarAyarlanmamissa_OperatorUcuKapalidir(string anahtar)
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(ayarlar => ayarlar["Operator:Key"] = "");

        (await fikstur.KurAsync("Ekipzen_deneme", anahtar: anahtar, uygulama: uygulama))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>E-posta gönderilemediği için davet adımında kalmış kurulum.</summary>
    private async Task<string> YarimKurulumAsync(string? eposta = null)
    {
        var veritabani = await fikstur.BosVeritabaniAsync();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            servisler: s => s.AddSingleton<IEmailSender>(new BozukEposta()));

        (await fikstur.KurAsync(veritabani, eposta: eposta, uygulama: uygulama))
            .StatusCode.Should().Be(HttpStatusCode.InternalServerError);

        var kayit = await fikstur.KayitAsync(veritabani);
        kayit!.Status.Should().Be(TenantStatus.Provisioning);
        (await fikstur.ErisimlerAsync(kayit.Id)).Should().BeEmpty();
        return veritabani;
    }

    private Task<AsyncServiceScope> FirmaKapsami(int firma) =>
        fikstur.Kimlik.Uygulama.Services.GetRequiredService<TenantScopeFactory>().OpenAsync(firma, CancellationToken.None);

    private static Task<int> NesneSayisiAsync(string veritabani) =>
        TestSunucusu.OkuAsync<int>(veritabani, "SELECT COUNT(*) FROM sys.objects WHERE is_ms_shipped = 0");

    private static async Task<string?> DamgaAsync(string veritabani)
    {
        var damga = await TestSunucusu.OkuAsync<string>(
            veritabani, "SELECT ISNULL(MAX(CONVERT(nvarchar(36), value)), '') FROM sys.extended_properties WHERE class = 0");
        return damga.Length == 0 ? null : damga;
    }

    private static async Task ReddedilirAsync(HttpResponseMessage yanit, string mesaj)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Errors!["DatabaseName"].Single().Should().Match(mesaj);
    }

    private static async Task CakisirAsync(HttpResponseMessage yanit, string mesaj)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Title.Should().Match(mesaj);
    }

    private sealed record Sorun(string? Title, Dictionary<string, string[]>? Errors);

    private sealed class AradaDamgaYazan(string veritabani) : SaveChangesInterceptor
    {
        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            await TestSunucusu.CalistirAsync(
                veritabani, $"EXEC sys.sp_addextendedproperty N'Ekipzen.DatabaseStamp', N'{Guid.NewGuid()}'");
            return result;
        }
    }

    private sealed class BozukEposta : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("E-posta sunucusu yanıt vermiyor.");
    }
}
