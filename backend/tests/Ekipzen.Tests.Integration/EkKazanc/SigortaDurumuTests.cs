using System.Net;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kimlik;
using Ekipzen.Tests.Integration.Puantaj;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.EkKazanc.Hesaplar;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.EkKazanc;

/// <summary>Personelin aylara göre sigorta ve vergi durumu; gerçek SQL Server ve gerçek erişim kapısıyla. Kişiler uydurmadır.</summary>
public sealed class SigortaDurumuTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private static readonly PayrollStatusValues Olagan =
        new(InsuranceStatus.FullCoverage, "05510", DisabilityDegree.None, AppliesMinimumWageExemption: true);

    private static readonly PayrollStatusValues Engelli = Olagan with { Incentive = "14857", Disability = DisabilityDegree.Second };

    /// <summary>
    /// Kabul ölçütü: durum değişince yeni ay eklenir, önceki aylar eski haliyle kalır. İki rol de yazar, öteki aynısını görür.
    /// </summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task DurumAyBasindanDegisir_OncekiAyEskiHaliyleKalir(AccessRole rol)
    {
        var yetkili = await PersonelAsync();
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, eposta);
        var musavir = yetkili with { Izin = yetkili.Izin with { Token = token } };
        var (yapan, bakan) = rol == AccessRole.CompanyAdmin ? (yetkili, musavir) : (musavir, yetkili);

        await TamamAsync(YazAsync(yapan, "2026-01", Olagan));
        await TamamAsync(YazAsync(yapan, "2026-12", Engelli));
        await TamamAsync(YazAsync(yapan, "2027-01", new(null, null, DisabilityDegree.First, null)));

        (await OkuAsync(bakan)).Select(d => (d.EffectiveFrom, d.IsCurrent, d.Values)).Should().Equal(
            (Tarih("2027-01-01"), false, new(null, null, DisabilityDegree.First, null)),
            (Tarih("2026-12-01"), true, Engelli),
            (Tarih("2026-01-01"), false, Olagan));

        await TamamAsync(SilAsync(yapan, (await OkuAsync(yapan)).Single(d => d.IsCurrent)));
        (await OkuAsync(bakan)).Single(d => d.IsCurrent).Values.Should().Be(Olagan, "silinince bir öncekine dönülür");
    }

    /// <summary>Ekran bu biçimi okur; alan adı değişirse ekranın testleri bunu göremez.</summary>
    [Fact]
    public async Task DurumVeKodListeleri_EkraninOkuduguBicimdedir()
    {
        var ayse = await PersonelAsync();
        await TamamAsync(YazAsync(ayse, "2026-12", Engelli));

        var durum = await (await ayse.GonderAsync(HttpMethod.Get, Adres(ayse))).Content.ReadAsStringAsync();
        var kodlar = await (await ayse.GonderAsync(HttpMethod.Get, $"{ayse.FirmaAdresi}/personel/kodlar")).Content.ReadAsStringAsync();

        durum.Should().StartWith("""[{"effectiveFrom":"2026-12-01","version":""").And.EndWith(
            """
            "isCurrent":true,"values":{"insurance":"FullCoverage","incentive":"14857","disability":"Second","appliesMinimumWageExemption":true}}]
            """.Trim());
        kodlar.Should().StartWith("""{"terminationReasons":[{"code":"01","name":""")
            .And.Contain("""
                "incentives":[{"code":"00000","name":"Teşvik yok"}
                """.Trim());
    }

    [Fact]
    public async Task GecersizDurum_NedeniyleReddedilir_HicbirSeyYazilmaz()
    {
        var ayse = await PersonelAsync();

        await HataAsync("2026-11", new(null, null, null, null), "Values", "En az bir alan seçilmeli.");
        await HataAsync("2026-11", Olagan with { Incentive = "5510" }, "Values.Incentive", "Kanun numarası SGK'nın teşvik listesinden seçilmeli.");
        await HataAsync("1999-01", Olagan, "EffectiveFrom", "Geçerli olduğu ay çok eski ya da çok ileride.");
        (await ayse.GonderAsync(HttpMethod.Put, $"{Adres(ayse)}/2026-11-02", new { values = Olagan })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        (await ayse.GonderAsync(HttpMethod.Put, $"{Adres(ayse)}/2026-11-01", new { version = (byte[]?)null })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        (await OkuAsync(ayse)).Should().BeEmpty();

        async Task HataAsync(string ay, PayrollStatusValues durum, string alan, string ileti)
        {
            var yanit = await YazAsync(ayse, ay, durum);
            yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SorunAsync(yanit)).Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(
                new KeyValuePair<string, string[]>(alan, [ileti]));
        }
    }

    /// <summary>Kabul ölçütü: öteki firma ve erişimi olmayan kişi ne görür ne değiştirir.</summary>
    [Fact]
    public async Task OtekiFirmadanVeBaskaPersonelden_GorunmezDegistirilemez()
    {
        var ayse = await PersonelAsync();
        await TamamAsync(YazAsync(ayse, "2026-01", Engelli));
        var kayit = (await OkuAsync(ayse)).Single();
        var komsu = await ayse.PersonelEkleAsync(ad: "Burak");
        (await OkuAsync(komsu)).Should().BeEmpty();
        await TamamAsync(SilAsync(komsu, kayit));

        var oteki = await PersonelAsync();
        oteki.Izin.Personel.Should().Be(ayse.Izin.Personel, "denemenin anlamı numaraların aynı olmasına bağlı");
        (await OkuAsync(oteki)).Should().BeEmpty();
        var yabanci = ayse with { Izin = ayse.Izin with { Token = oteki.Izin.Token } };
        var olmayan = oteki with { Izin = oteki.Izin with { Personel = komsu.Izin.Personel } };
        foreach (var kimse in new[] { yabanci, olmayan })
        {
            HttpResponseMessage[] yanitlar =
            [
                await kimse.GonderAsync(HttpMethod.Get, Adres(kimse)), await YazAsync(kimse, "2026-02", Olagan), await SilAsync(kimse, kayit),
            ];
            yanitlar.Should().OnlyContain(y => y.StatusCode == HttpStatusCode.NotFound);
        }

        (await OkuAsync(ayse)).Should().ContainSingle().Which.Should().BeEquivalentTo(kayit);
    }

    [Fact]
    public async Task DuzeltmeVeSilme_GorulenSurumeBaglidir_YanitiUlasmayanYinelenir()
    {
        var ayse = await PersonelAsync();
        await TamamAsync(YazAsync(ayse, "2026-11", Olagan));
        await TamamAsync(YazAsync(ayse, "2026-11", Olagan));
        await CakisirAsync(YazAsync(ayse, "2026-11", Engelli));
        var ilk = (await OkuAsync(ayse)).Single();

        await TamamAsync(YazAsync(ayse, "2026-11", Engelli, ilk.Version));
        await CakisirAsync(YazAsync(ayse, "2026-11", Olagan, ilk.Version));
        await CakisirAsync(SilAsync(ayse, ilk));

        var son = (await OkuAsync(ayse)).Single();
        son.Values.Should().Be(Engelli);
        await TamamAsync(SilAsync(ayse, son));
        await TamamAsync(SilAsync(ayse, son));
        await CakisirAsync(YazAsync(ayse, "2026-11", Olagan, son.Version));
    }

    /// <summary>Aynı anda gelen istekler ya yazılır ya nedeniyle reddedilir; hiçbiri beklenmeyen hatayla bitmez.</summary>
    [Fact]
    public async Task AyniAndaYazmaVeSilme_TekKayitBirakir_HataVermez()
    {
        var ayse = await PersonelAsync();
        for (var tur = 1; tur <= 24; tur++)
        {
            var ay = $"{new DateOnly(2024, 12, 1).AddMonths(tur):yyyy-MM}";
            await YapilirYaDaCakisirAsync([.. Enumerable.Range(0, 4).Select(_ => YazAsync(ayse, ay, Olagan))]);
            var kayit = (await OkuAsync(ayse))[0];
            await YapilirYaDaCakisirAsync(
                [YazAsync(ayse, ay, Engelli, kayit.Version), SilAsync(ayse, kayit), SilAsync(ayse, kayit)]);
        }

        (await OkuAsync(ayse)).Should().OnlyContain(d => d.Values == Engelli, "düzeltme kazandıysa kayıt durur, silme kazandıysa gider");

        static async Task YapilirYaDaCakisirAsync(Task<HttpResponseMessage>[] istekler) =>
            (await Task.WhenAll(istekler)).Select(y => y.StatusCode).Should()
                .OnlyContain(d => d == HttpStatusCode.NoContent || d == HttpStatusCode.Conflict).And.Contain(HttpStatusCode.NoContent);
    }

    /// <summary>Yeniden işe alınanın eski durumu yeni döneme taşınmaz: arada emekli olmuş, teşviki bitmiş olabilir.</summary>
    [Fact]
    public async Task YenidenIseAlinanda_EskiDurumGecerliDegildir()
    {
        var ayse = await PersonelAsync();
        await TamamAsync(YazAsync(ayse, "2025-01", Olagan));
        var kart = await ayse.Izin.KartAsync();
        (await ayse.Izin.KartiDuzeltAsync(kart, kart.Employee with { TerminationDate = Tarih("2026-06-30") })).EnsureSuccessStatusCode();
        kart = await ayse.Izin.KartAsync();
        (await ayse.Izin.YenidenIseAlAsync(kart, kart.Employee with { HireDate = Tarih("2026-11-02"), TerminationDate = null }))
            .EnsureSuccessStatusCode();

        (await OkuAsync(ayse)).Should().ContainSingle().Which.IsCurrent.Should().BeFalse();
        await TamamAsync(YazAsync(ayse, "2026-11", Engelli));
        (await OkuAsync(ayse)).Single(d => d.IsCurrent).Values.Should().Be(Engelli);
    }

    /// <summary>
    /// Engellilik ve onu ele veren teşvik numarası veritabanında şifrelidir; bütün düzeyler açık günlükte ve hata yanıtlarında
    /// görünmez.
    /// </summary>
    [Fact]
    public async Task EngellilikVeTesvik_Sifreli_GunlugeVeHataYanitinaDusmez()
    {
        var gunluk = new Gunluk();
        var ayse = await PersonelAsync();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var izlenen = ayse with { Izin = ayse.Izin with { Uygulama = uygulama } };

        await TamamAsync(YazAsync(izlenen, "2026-11", Engelli));
        (await OkuAsync(izlenen)).Should().ContainSingle();
        HttpResponseMessage[] hatalar =
        [
            await YazAsync(izlenen, "2026-11", Engelli with { Disability = DisabilityDegree.Third }), await YazAsync(izlenen, "1999-01", Engelli),
        ];
        hatalar.Select(h => (int)h.StatusCode).Should().Equal(409, 400);

        // "14857" yalnız başına aranmaz: süre ya da şifreli metin rastgele içerebilir.
        string[] gizliler = ["Second", "Third", "\"14857\"", "'14857'", "= 14857"];
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [EmployeePayrollStatuses]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();
        (await TestSunucusu.OkuAsync<string>(ayse.Izin.Firma.DatabaseName, "SELECT (SELECT * FROM EmployeePayrollStatuses FOR JSON PATH)"))
            .Should().Contain("DisabilityProtected").And.Contain("IncentiveProtected").And.NotContainAny("Second", "\"14857\"");
    }

    /// <summary>"Yok" ile dolu olan ayırt edilemez: ikisinin de şifreli hali aynı uzunluktadır.</summary>
    [Fact]
    public async Task SifreliAlaninUzunlugu_DegeriEleVermez()
    {
        var ayse = await PersonelAsync();
        await TamamAsync(YazAsync(ayse, "2026-01", Olagan with { Incentive = InsuranceIncentives.None }));
        await TamamAsync(YazAsync(ayse, "2026-02", Engelli));

        (await TestSunucusu.OkuAsync<int>(ayse.Izin.Firma.DatabaseName,
            "SELECT COUNT(DISTINCT CONCAT(LEN(IncentiveProtected), '-', LEN(DisabilityProtected))) FROM EmployeePayrollStatuses")).Should().Be(1);
    }

    /// <summary>Anahtarı kaybolan kayıt "girilmemiş" sanılmaz; yenisi üstüne yazılabilir.</summary>
    [Fact]
    public async Task SifresiAcilamayanKayit_BelirtilirVeDuzeltilebilir()
    {
        var ayse = await PersonelAsync();
        await TamamAsync(YazAsync(ayse, "2026-11", Olagan));
        await TestSunucusu.CalistirAsync(ayse.Izin.Firma.DatabaseName, "UPDATE EmployeePayrollStatuses SET DisabilityProtected = N'bozuk'");

        var kayit = (await OkuAsync(ayse)).Single();
        kayit.Values.Should().BeNull();
        await TamamAsync(YazAsync(ayse, "2026-11", Olagan, kayit.Version));
        (await OkuAsync(ayse)).Single().Values.Should().Be(Olagan);
    }

    /// <summary>Uygulamayı atlayan bir yazma da ay ortasında başlayan kayıt bırakamaz.</summary>
    [Fact]
    public async Task Veritabani_AyOrtasindaBaslayanKaydiAlmaz()
    {
        var ayse = await PersonelAsync();

        var yaz = () => TestSunucusu.CalistirAsync(ayse.Izin.Firma.DatabaseName, """
            INSERT INTO EmployeePayrollStatuses (TenantId, EmployeeId, EffectiveFrom, CreatedAtUtc, CreatedByUserId)
            SELECT 1, MIN(Id), '2026-11-02', SYSUTCDATETIME(), N'd' FROM Employees
            """);

        (await yaz.Should().ThrowAsync<Exception>()).WithMessage("*CK_EmployeePayrollStatuses_Month*");
    }

    private static string Adres(Puantajlar kisi) => $"{kisi.PersonelAdresi}/sigorta-durumu";

    private static Task<HttpResponseMessage> YazAsync(Puantajlar kisi, string ay, PayrollStatusValues durum, byte[]? surum = null) =>
        kisi.GonderAsync(HttpMethod.Put, $"{Adres(kisi)}/{ay}-01", new { version = surum, values = durum });

    private static Task<HttpResponseMessage> SilAsync(Puantajlar kisi, PayrollStatusDto kayit) =>
        kisi.GonderAsync(HttpMethod.Post, $"{Adres(kisi)}/{kayit.EffectiveFrom:yyyy-MM-dd}/sil", new { version = kayit.Version });

    private static async Task<List<PayrollStatusDto>> OkuAsync(Puantajlar kisi) =>
        await OkuAsync<List<PayrollStatusDto>>(await kisi.GonderAsync(HttpMethod.Get, Adres(kisi)));

    private static async Task CakisirAsync(Task<HttpResponseMessage> istek)
    {
        var yanit = await istek;
        yanit.StatusCode.Should().Be(HttpStatusCode.Conflict, await yanit.Content.ReadAsStringAsync());
        (await SorunAsync(yanit)).Code.Should().Be("record_changed");
    }

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<Puantajlar> PersonelAsync()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        return await new Puantajlar(new Izinler(fikstur, firma, token, 0)).PersonelEkleAsync();
    }
}
