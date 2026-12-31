using System.Net;
using Ekipzen.Application.Features.Access;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Bordro;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kapanis;
using Ekipzen.Tests.Integration.Puantaj;
using Ekipzen.Tests.Integration.Saklama;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Calisan;

/// <summary>İki veritabanının geçişi, içinde kayıt varken geri alınıp yeniden uygulanır. Var olan kayıt bozulmaz.</summary>
public sealed class GecisTests : IAsyncLifetime
{
    private readonly FirmaFiksturu _fikstur = new();

    public Task InitializeAsync() => _fikstur.InitializeAsync();

    public Task DisposeAsync() => _fikstur.DisposeAsync();

    [Fact]
    public async Task PlatformGecisi_GeriAlinipYenidenUygulanir_YetkiliErisimiKalir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(_fikstur);
        await yetkili.MusavirAsync();
        var calisan = await yetkili.CalisanAsync();
        (await yetkili.GirisiKapatAsync(calisan.Personel)).EnsureSuccessStatusCode();
        await yetkili.CalisanAsync(calisan.Personel, calisan.Eposta, calisan.Token);
        await using var baglam = _fikstur.Kimlik.Veritabani.YeniBaglam();

        await OncesineDonAsync(baglam, "EmployeeLogins");
        (await _fikstur.Kimlik.GirisDeneAsync(calisan.Eposta.ToUpperInvariant(), "yanlis")).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "hesap aranabiliyor");
        (await AdresDiziniAsync()).Should().Be("Turkish_CI_AS 1");

        (await RollerAsync()).Should().BeEquivalentTo(["CompanyAdmin", "Advisor"], "önceki sürüm çalışan rolünü tanımaz");

        await baglam.Database.MigrateAsync();
        (await AdresDiziniAsync()).Should().Be("Latin1_General_100_BIN2 1");
        (await _fikstur.Kimlik.BenKimimAsync(yetkili.Token)).IsSuccessStatusCode.Should().BeTrue();
        await _fikstur.Kimlik.SifirlamaTokeniAsync(yetkili.Eposta);

        (await _fikstur.ErisimlerAsync(yetkili.Firma.Id)).Should().HaveCount(2)
            .And.OnlyContain(e => e.EmployeeId == null && e.RevokedAtUtc == null);
        (await yetkili.GirisAsync(calisan.Personel)).State.Should().Be(EmployeeLoginState.None);
        await yetkili.CalisanAsync(calisan.Personel, calisan.Eposta, calisan.Token);
        (await calisan.KapiAsync()).IsSuccessStatusCode.Should().BeTrue();

        Task<string> AdresDiziniAsync() => TestSunucusu.OkuAsync<string>(_fikstur.Kimlik.Veritabani.Ad, """
            SELECT CONCAT(c.collation_name, ' ', i.is_unique) FROM sys.columns c
            JOIN sys.index_columns k ON k.object_id = c.object_id AND k.column_id = c.column_id
            JOIN sys.indexes i ON i.object_id = k.object_id AND i.index_id = k.index_id
            WHERE i.name = N'EmailIndex' AND c.name = N'NormalizedEmail'
            """);

        async Task<string[]> RollerAsync() => (await TestSunucusu.OkuAsync<string>(
            _fikstur.Kimlik.Veritabani.Ad, "SELECT STRING_AGG(Role, ',') FROM TenantAccesses")).Split(',');
    }

    [Fact]
    public async Task FirmaGecisi_GeriAlinipYenidenUygulanir_IzinVeArsivKalir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(_fikstur);
        var calisan = await yetkili.CalisanAsync();
        var izinler = new Izinler(_fikstur, yetkili.Firma, yetkili.Token, calisan.Personel);
        (await izinler.DuzenYazAsync(Izinler.DuzenGunu, Izinler.Hafta())).EnsureSuccessStatusCode();
        await izinler.OnaylaAsync(await izinler.GirAsync(Izinler.IzinKarti("2026-11-02", "2026-11-04")));
        var gonderi = await calisan.GonderAsync();
        (await yetkili.KabulAsync(calisan.Personel, gonderi.Id, new DocumentDetails { Type = "health_report" })).EnsureSuccessStatusCode();
        await using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        baglam.Database.SetConnectionString(TestSunucusu.BaglantiDizesi(yetkili.Firma.DatabaseName));

        await OncesineDonAsync(baglam, "EmployeeSelfService");
        (await TestSunucusu.OkuAsync<int>(yetkili.Firma.DatabaseName,
            "SELECT COUNT(*) FROM sys.columns WHERE name IN (N'RequestedByEmployee', N'MessageToEmployeeProtected')")).Should().Be(0);
        await baglam.Database.MigrateAsync();

        var izin = (await calisan.IzinlerAsync()).Requests.Should().ContainSingle().Which;
        (izin.Days, izin.CanTakeBack).Should().Be((3, false));
        var belgeler = await calisan.BelgelerAsync();
        belgeler.Submissions.Should().BeEmpty("gönderim kaydı geri dönüşte silinir");
        belgeler.OnFile.Should().ContainSingle("kabul edilen belge arşivde kalır");
        await calisan.GonderAsync();
    }

    [Fact]
    public async Task ErisimKaydiGecisi_GeriAlinipYenidenUygulanir_BelgelerVeKorumaKalir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(_fikstur);
        var calisan = await yetkili.CalisanAsync();
        var belge = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        var dosya = $"personel/{calisan.Personel}/belgeler/{belge.Id}/dosya";
        (await yetkili.GetirAsync(dosya)).EnsureSuccessStatusCode();
        await using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        baglam.Database.SetConnectionString(TestSunucusu.BaglantiDizesi(yetkili.Firma.DatabaseName));

        await OncesineDonAsync(baglam, "DocumentOpenings");
        (await yetkili.GetirAsync(dosya)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, "tabloları geride olan firma kapalıdır");
        await baglam.Database.MigrateAsync();

        (await yetkili.ArsivAsync(calisan.Personel)).Should().ContainSingle();
        (await yetkili.GetirAsync(dosya)).EnsureSuccessStatusCode();
        (await TestSunucusu.OkuAsync<int>(yetkili.Firma.DatabaseName, "SELECT COUNT(*) FROM DocumentOpenings")).Should().Be(1);
        await FluentActions.Awaiting(() => TestSunucusu.CalistirAsync(yetkili.Firma.DatabaseName, "DELETE FROM DocumentOpenings"))
            .Should().ThrowAsync<Microsoft.Data.SqlClient.SqlException>();
    }

    /// <summary>Kabul ölçütü: içinde personel, ücret ve biten dönem olan firmanın tabloları yükseltilir; var olan hiçbir şey değişmez.</summary>
    [Fact]
    public async Task KartAlanlariGecisi_DoluTablodaUygulanir_GeriAlinir_YenidenUygulanir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(_fikstur);
        var izinler = new Izinler(_fikstur, yetkili.Firma, yetkili.Token, await yetkili.PersonelEkleAsync());
        var hesap = new Hesaplar(new Puantajlar(izinler));
        await Hesaplar.TamamAsync(hesap.UcretYazAsync("2026-01", 45_000m));
        var kart = await izinler.KartAsync();
        var ayrilan = kart.Employee with { TerminationDate = Izinler.Tarih("2026-06-30") };
        (await izinler.KartiDuzeltAsync(kart, ayrilan)).EnsureSuccessStatusCode();
        (await izinler.YenidenIseAlAsync(await izinler.KartAsync(), kart.Employee with { HireDate = Izinler.Tarih("2026-09-01") }))
            .EnsureSuccessStatusCode();
        var once = (await izinler.KartAsync(), await hesap.UcretlerAsync());
        await using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        baglam.Database.SetConnectionString(TestSunucusu.BaglantiDizesi(yetkili.Firma.DatabaseName));

        for (var tur = 0; tur < 2; tur++)
        {
            await OncesineDonAsync(baglam, "PayrollCardFields");
            (await YeniAlanSayisiAsync()).Should().Be(0);
            await baglam.Database.MigrateAsync();

            (await izinler.KartAsync()).Should().BeEquivalentTo(once.Item1, o => o.Excluding(k => k.Version));
            (await hesap.UcretlerAsync()).Should().BeEquivalentTo(once.Item2);
            (await YeniAlanSayisiAsync()).Should().Be(3);
            await Hesaplar.TamamAsync(hesap.Puantaj.GonderAsync(HttpMethod.Put, $"{hesap.Puantaj.PersonelAdresi}/sigorta-durumu/2026-09-01",
                new { values = new PayrollStatusValues(InsuranceStatus.FullCoverage, "05510", null, null) }));
        }

        Task<int> YeniAlanSayisiAsync() => TestSunucusu.OkuAsync<int>(yetkili.Firma.DatabaseName, """
            SELECT (SELECT COUNT(*) FROM sys.columns WHERE name = N'TerminationReasonProtected')
                + (SELECT COUNT(*) FROM sys.tables WHERE name = N'EmployeePayrollStatuses')
            """);
    }

    /// <summary>
    /// Kabul ölçütü: dolu tabloda ileri, geri ve yeniden. "Yüksekokul ya da üniversite" yazılmış kart tahminle üniversite olmaz;
    /// yarıda kesilen geçiş hiçbir iz bırakmaz ve yeniden denenince tamamlanır.
    /// </summary>
    [Fact]
    public async Task DosyaGecisi_DoluTablodaUygulanir_YaridaKesilinceIzBirakmaz()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(_fikstur);
        var izinler = new Izinler(_fikstur, yetkili.Firma, yetkili.Token, await yetkili.PersonelEkleAsync());
        var kart = await izinler.KartAsync();
        (await izinler.KartiDuzeltAsync(kart, kart.Employee with { Gender = Gender.Female, EducationLevel = EducationLevel.College }))
            .EnsureSuccessStatusCode();
        await using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        baglam.Database.SetConnectionString(TestSunucusu.BaglantiDizesi(yetkili.Firma.DatabaseName));

        await OncesineDonAsync(baglam, "PayrollFiles");
        (await OgrenimVeIzAsync()).Should().Be("University 0");

        // Son adımın yerini tutan bir ad: önceki adımların hepsi yapıldıktan sonra geçiş hata verir.
        await TestSunucusu.CalistirAsync(yetkili.Firma.DatabaseName,
            "EXEC(N'CREATE VIEW [TR_PayrollFileDownloads_Immutable] AS SELECT 1 AS Bir')");
        await FluentActions.Awaiting(() => baglam.Database.MigrateAsync()).Should().ThrowAsync<SqlException>();
        (await OgrenimVeIzAsync()).Should().Be("University 0", "yarım kalan geçiş geri alınır");
        await TestSunucusu.CalistirAsync(yetkili.Firma.DatabaseName, "DROP VIEW [TR_PayrollFileDownloads_Immutable]");

        for (var tur = 0; tur < 2; tur++)
        {
            await baglam.Database.MigrateAsync();
            (await OgrenimVeIzAsync()).Should().Be("HigherEducation 2");
            (await izinler.KartAsync()).Employee.Should().BeEquivalentTo(
                kart.Employee with { EducationLevel = EducationLevel.HigherEducation }, "cinsiyet geri dönüşte silinir, ötekiler kalır");
            await OncesineDonAsync(baglam, "PayrollFiles");
            (await OgrenimVeIzAsync()).Should().Be("University 0");
        }

        await baglam.Database.MigrateAsync();

        Task<string> OgrenimVeIzAsync() => TestSunucusu.OkuAsync<string>(yetkili.Firma.DatabaseName, """
            SELECT CONCAT((SELECT MAX(EducationLevel) FROM Employees), ' ',
                (SELECT COUNT(*) FROM sys.columns WHERE name = N'Gender') + (SELECT COUNT(*) FROM sys.tables WHERE name = N'PayrollFileDownloads'))
            """);
    }

    /// <summary>
    /// Kabul ölçütü: içinde puantaj, izin, ücret ve kural olan firmanın tabloları yükseltilir, geri alınır, yeniden yükseltilir; ayın
    /// sayıları değişmez ve ay kapatılabilir. Ay ortasında başlayan ücret eski tabloya sığmaz: geri alma o satırı silmez, durur.
    /// </summary>
    [Fact]
    public async Task AyKapanisiGecisi_DoluTablodaUygulanir_GeriAlinir_YenidenUygulanir()
    {
        var ayse = await Kapanislar.HazirAsync(_fikstur);
        await Hesaplar.TamamAsync(ayse.Hesap.KuralYazAsync(firma: true, "2026-01", null, (PayItem.DailyMeal, 100m)));
        await Hesaplar.TamamAsync(ayse.Hesap.KuralYazAsync(firma: false, "2026-01", null, (PayItem.Overtime, 2m)));
        await ayse.Puantaj.YazAsync(Puantajlar.Calisma("2026-11-10", 60));
        await ayse.Puantaj.RaporAsync("2026-11-16", "2026-11-17");
        var once = (await ayse.AyAsync()).Fingerprint;
        await using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        baglam.Database.SetConnectionString(TestSunucusu.BaglantiDizesi(ayse.Veritabani));

        for (var tur = 0; tur < 2; tur++)
        {
            await OncesineDonAsync(baglam, "MonthClosings");
            (await TestSunucusu.OkuAsync<int>(ayse.Veritabani,
                "SELECT COUNT(*) FROM sys.objects WHERE name IN (N'MonthClosings', N'ClosedEmployees', N'TR_MonthClosings_Keep')")).Should().Be(0);
            await baglam.Database.MigrateAsync();

            (await ayse.AyAsync()).Fingerprint.Should().Be(once);
            await ayse.GeriAcAsync(await ayse.KapatAsync());
        }

        await ayse.CikipDonsunAsync("2026-11-20", "2026-11-23");
        await Hesaplar.TamamAsync(ayse.Hesap.UcretYazAsync("2026-11-23", 50_000m));
        var geriAl = () => OncesineDonAsync(baglam, "MonthClosings");
        (await geriAl.Should().ThrowAsync<SqlException>()).WithMessage("*CK_EmployeeWages_Month*");

        // Sonradan eklenen geçişler duran adımdan önce geri alındı; firma onlar yeniden uygulanınca açılır.
        await baglam.Database.MigrateAsync();
        (await ayse.Hesap.UcretlerAsync()).Should().HaveCount(2);
        (await ayse.AyAsync()).History.Should().ContainSingle("yarım kalan geri alma hiçbir şeyi silmez");
    }

    /// <summary>
    /// Kabul ölçütü: kapalı ayı olan firmanın tabloları yükseltilir, geri alınır, yeniden yükseltilir; kapanış ve ayın sayıları değişmez.
    /// Geri alma onaylı bordroları siler, ay yeniden onaylanabilir.
    /// </summary>
    [Fact]
    public async Task BordroGecisi_KapaliAyiOlanFirmadaUygulanir_GeriAlinir_YenidenUygulanir()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(_fikstur);
        var once = await yetkili.Kapanis.AyAsync();
        await using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        baglam.Database.SetConnectionString(TestSunucusu.BaglantiDizesi(yetkili.Kapanis.Veritabani));

        for (var tur = 0; tur < 2; tur++)
        {
            await OncesineDonAsync(baglam, "Payrolls");
            (await TestSunucusu.OkuAsync<int>(yetkili.Kapanis.Veritabani, """
                SELECT COUNT(*) FROM sys.objects WHERE name IN
                    (N'ApprovedPayrolls', N'ApprovedPayslips', N'MonthlyPayRecords', N'PayrollSettings', N'TR_ApprovedPayrolls_Keep')
                """)).Should().Be(0);
            await baglam.Database.MigrateAsync();

            (await yetkili.Kapanis.AyAsync()).Should().BeEquivalentTo(once);
            await Hesaplar.TamamAsync(yetkili.AyarYazAsync());
            await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(Bordrolar.Matrah));
            await musavir.OnaylaAsync();
        }
    }

    /// <summary>
    /// Kabul ölçütü: arşivi ve gönderisi olan firmanın tabloları yükseltilir, geri alınır, yeniden yükseltilir; belgeler ve kimin
    /// açtığı değişmez. Yarıda kesilen geçiş hiçbir iz bırakmaz ve yeniden denenince tamamlanır. Belge silinmiş firmada geri alınmaz.
    /// </summary>
    [Fact]
    public async Task SaklamaSuresiGecisi_DoluTablodaUygulanir_YaridaKesilinceIzBirakmaz()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(_fikstur);
        var firma = new Saklamalar(yetkili);
        var calisan = await yetkili.CalisanAsync(await yetkili.PersonelEkleAsync(giris: Saklamalar.Giris));
        await yetkili.ArsiveEkleAsync(calisan.Personel, "photo", "uydurma açıklama");
        await calisan.GonderAsync("diploma");
        await yetkili.CikisYazAsync(calisan.Personel, Saklamalar.EskiAyrilis);
        var once = await firma.DolanlarAsync(calisan.Personel);
        (await firma.DosyaAsync(calisan.Personel, 1)).EnsureSuccessStatusCode();
        await using var baglam = new TenantDbContextFactory().CreateDbContext([]);
        baglam.Database.SetConnectionString(TestSunucusu.BaglantiDizesi(firma.Veritabani));

        await OncesineDonAsync(baglam, "DocumentRetention");
        (await IzAsync()).Should().Be(0);
        await TestSunucusu.CalistirAsync(firma.Veritabani, "EXEC(N'CREATE VIEW [TR_DocumentErasures_Keep] AS SELECT 1 AS Bir')");
        await FluentActions.Awaiting(() => baglam.Database.MigrateAsync()).Should().ThrowAsync<SqlException>();
        await TestSunucusu.CalistirAsync(firma.Veritabani, "DROP VIEW [TR_DocumentErasures_Keep]");
        (await IzAsync()).Should().Be(0, "yarım kalan geçiş geri alınır");

        for (var tur = 0; tur < 2; tur++)
        {
            await baglam.Database.MigrateAsync();
            (await IzAsync()).Should().Be(5);
            (await firma.DolanlarAsync(calisan.Personel)).Should().BeEquivalentTo(once, o => o.Excluding(b => b.Version));
            (await firma.SayAsync("DocumentOpenings")).Should().Be(1);
            await OncesineDonAsync(baglam, "DocumentRetention");
            (await IzAsync()).Should().Be(0);
        }

        await baglam.Database.MigrateAsync();
        (await firma.SilAsync(calisan.Personel, [.. await firma.DolanlarAsync(calisan.Personel)])).Should().Be(0);
        var geriAl = () => OncesineDonAsync(baglam, "DocumentRetention");
        (await geriAl.Should().ThrowAsync<SqlException>()).WithMessage("*kalıcı olarak silinmiş belge var*");

        // Sonradan eklenen geçişler duran adımdan önce geri alındı; firma onlar yeniden uygulanınca açılır.
        await baglam.Database.MigrateAsync();
        (await firma.SilinenlerAsync()).Total.Should().Be(2, "silmenin kaydı kaybolmaz");

        Task<int> IzAsync() => TestSunucusu.OkuAsync<int>(firma.Veritabani, """
            SELECT (SELECT COUNT(*) FROM sys.columns WHERE name = N'ErasedAtUtc')
                + (SELECT COUNT(*) FROM sys.objects WHERE name IN (N'DocumentErasures', N'RetentionSettings', N'TR_DocumentErasures_Keep'))
            """);
    }

    /// <summary>Geçişten hemen öncekine döner; sonradan eklenen geçişler de geri alınır.</summary>
    private static Task OncesineDonAsync(DbContext baglam, string gecis)
    {
        var hepsi = baglam.Database.GetMigrations().ToList();
        var sira = hepsi.FindIndex(g => g.EndsWith($"_{gecis}", StringComparison.Ordinal));
        sira.Should().BePositive();
        return baglam.Database.MigrateAsync(hepsi[sira - 1]);
    }
}
