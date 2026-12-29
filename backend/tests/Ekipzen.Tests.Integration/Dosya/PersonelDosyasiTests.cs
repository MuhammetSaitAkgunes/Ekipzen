using System.Globalization;
using System.Net;
using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.PayrollFiles;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using ExcelDataReader;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Dosya;

/// <summary>Müşavirin indirdiği personel dosyası; gerçek erişim kapısı ve SQL Server. Kişiler uydurmadır.</summary>
public sealed class PersonelDosyasiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string KayitYazan = "INSERT INTO [PayrollFileDownloads]";
    private const string Iban = "TR330006100519786457841326";

    private static readonly DateOnly Kasim = new(2026, 11, 1);

    private static readonly EmployeeCard Tam = new()
    {
        FirstName = "Ayşe",
        LastName = "Yılmaz",
        HireDate = new DateOnly(2026, 11, 2),
        NationalId = "11111111110",
        Iban = Iban,
        Gender = Gender.Female,
        EducationLevel = EducationLevel.University,
        Address = "Deneme Mah. 1. Sok. No: 2, İzmit",
    };

    /// <summary>Kabul ölçütü: yetkili de müşavir de indirir, dosya kartın ve o ayın bilgileridir, kaydı düşer.</summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task Dosya_KartinVeOAyinBilgileriyleIner_KaydiDuser(AccessRole rol)
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var indiren = rol == AccessRole.CompanyAdmin ? yetkili : await yetkili.MusavirAsync();
        var ayse = await EkleAsync(yetkili, Tam);
        await UcretVeDurumAsync(yetkili, ayse, "2026-11", 35_300m);
        await UcretVeDurumAsync(yetkili, ayse, "2026-12", 40_000m);

        foreach (var bicim in await BicimlerAsync(indiren))
        {
            var yanit = await IndirAsync(indiren, bicim.Code, (ayse, Tam.HireDate));

            yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
            yanit.Headers.CacheControl!.NoStore.Should().BeTrue();
            var ad = yanit.Content.Headers.ContentDisposition!.FileNameStar;
            ad.Should().StartWith("deneme-ltd-sti-personel-2026-11.xls").And.NotContain("Ayşe");
            var hucreler = Oku(await yanit.Content.ReadAsByteArrayAsync());
            hucreler.Should().Contain(["Ayşe", "Yılmaz", "11111111110", 35_300d, Iban, "Üniversite", Tam.Address!])
                .And.NotContain(40_000d, "sonraki ayın ücreti bu dosyada yoktur");
        }

        var kayitlar = await KayitlarAsync(yetkili);
        kayitlar.Items.Select(k => k.Format).Should().Equal((await BicimlerAsync(yetkili)).Select(b => b.Name).Reverse());
        kayitlar.Items.Should().OnlyContain(k => k.Email == indiren.Eposta && k.Role == rol && k.Kind == PayrollFileKind.Employees
            && k.Month == Kasim && k.RowCount == 1 && k.DownloadedAtUtc > DateTime.UtcNow.AddMinutes(-5));
    }

    /// <summary>Kabul ölçütü: kimde neyin eksik olduğu indirmeden önce görünür; eksiği olan kişiyle dosya hiç üretilmez.</summary>
    [Fact]
    public async Task EksikZorunluAlan_OnceSoylenir_DosyayaSessizceBosGitmez()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var ayse = await EkleAsync(yetkili, Tam);
        await UcretVeDurumAsync(yetkili, ayse, "2026-11", 35_300m);
        var burak = await EkleAsync(yetkili, new EmployeeCard { FirstName = "Burak", LastName = "Kaya", HireDate = new(2025, 1, 6) });
        var bicim = await ZorunluAlaniOlanBicimAsync(yetkili);

        var kisiler = await KisilerAsync(yetkili, bicim);

        kisiler.Select(k => (k.EmployeeId, k.Preselected, k.Missing.Count)).Should().Equal((ayse, true, 0), (burak, false, 4));
        (await IndirAsync(yetkili, bicim, (ayse, Tam.HireDate), (burak, new(2025, 1, 6)))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await IndirAsync(yetkili, bicim, (ayse, new(2026, 11, 3)))).StatusCode.Should().Be(HttpStatusCode.Conflict, "bu dönem artık yok");
        (await IndirAsync(yetkili, bicim)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await IndirAsync(yetkili, "yok", (ayse, Tam.HireDate))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await KayitlarAsync(yetkili)).Total.Should().Be(0, "verilmeyen dosya indirilmiş görünmez");
    }

    /// <summary>O ay hiç çalışmayan listede yoktur; aynı ay çıkıp yeniden giren iki satırdır ve dönemleri karışmaz.</summary>
    [Fact]
    public async Task AyinCalisanlari_IkiDonemliKisiIkiSatir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var ayse = await EkleAsync(yetkili, Tam with { HireDate = new(2025, 1, 6) });
        await UcretVeDurumAsync(yetkili, ayse, "2026-01", 30_000m);
        await yetkili.CikisYazAsync(ayse, new(2026, 11, 10));
        await yetkili.YenidenIseAlAsync(ayse, new(2026, 11, 16));
        await EkleAsync(yetkili, Tam with { FirstName = "Can", NationalId = null, HireDate = new(2026, 12, 1) });
        var bicim = await ZorunluAlaniOlanBicimAsync(yetkili);

        var kisiler = await KisilerAsync(yetkili, bicim);

        kisiler.Select(k => (k.EmployeeId, k.HireDate, k.TerminationDate, k.Preselected)).Should().Equal(
            (ayse, new(2025, 1, 6), new DateOnly(2026, 11, 10), false), (ayse, new(2026, 11, 16), null, true));
        kisiler[0].Missing.Should().BeEmpty();
        kisiler[1].Missing.Should().Equal(["Ücret (yok ya da okunamıyor)"], "biten dönemin ücreti yeni döneme taşınmaz");
    }

    /// <summary>Kabul ölçütü: çalışan ve başka firmanın insanları ne listeyi ne dosyayı ne kaydı görür.</summary>
    [Fact]
    public async Task CalisanVeBaskaFirma_HicbirUcuGoremez()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync(await EkleAsync(yetkili, Tam));
        var komsu = await FirmaTarafi.YetkiliAsync(fikstur) with { Firma = yetkili.Firma };
        var bicim = (await BicimlerAsync(yetkili))[^1].Code;

        foreach (var kisi in new Kisi[] { calisan, komsu })
        {
            HttpResponseMessage[] yanitlar =
            [
                await kisi.GetirAsync("dosyalar/bicimler"),
                await kisi.GetirAsync($"dosyalar/personel?format={bicim}&year=2026&month=11"),
                await kisi.GetirAsync("dosyalar/indirmeler"),
                await IndirAsync(kisi, bicim, (calisan.Personel, Tam.HireDate)),
            ];

            yanitlar.Select(y => y.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.NotFound);
        }

        var musavir = await (await (await yetkili.MusavirAsync()).GetirAsync("dosyalar/indirmeler")).Content.ReadAsStringAsync();
        musavir.Should().Contain("company_admin_required");
    }

    [Fact]
    public async Task IndirmeKaydi_DegistirilemezVeSilinemez()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var ayse = await EkleAsync(yetkili, Tam);
        (await IndirAsync(yetkili, (await ZorunsuzBicimAsync(yetkili)), (ayse, Tam.HireDate))).EnsureSuccessStatusCode();

        foreach (var sql in new[] { "UPDATE PayrollFileDownloads SET DownloadedByEmail = N'baskasi@ornek.test'", "DELETE FROM PayrollFileDownloads" })
        {
            await FluentActions.Awaiting(() => TestSunucusu.CalistirAsync(yetkili.Firma.DatabaseName, sql))
                .Should().ThrowAsync<SqlException>(sql);
        }

        (await KayitlarAsync(yetkili)).Items.Should().ContainSingle().Which.Email.Should().Be(yetkili.Eposta);
    }

    /// <summary>Kayıt yazılamıyorsa dosya verilmez: izsiz indirme olmaz.</summary>
    [Fact]
    public async Task KayitYazilamazsa_DosyaVerilmez()
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(new KomutuDegistiren(KayitYazan, "SELECT 1/0"))));
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var ayse = await EkleAsync(yetkili, Tam);

        var yanit = await IndirAsync(
            yetkili with { Uygulama = uygulama }, await ZorunsuzBicimAsync(yetkili), (ayse, Tam.HireDate));

        yanit.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        yanit.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await KayitlarAsync(yetkili)).Total.Should().Be(0);
    }

    /// <summary>
    /// Kabul ölçütü: bütün düzeyler açık günlükle, inen ve reddedilen dosyada kişinin bilgisi günlüğe ve hata yanıtına
    /// düşmez; önizleme de değerleri değil yalnız eksiklerin adını taşır.
    /// </summary>
    [Fact]
    public async Task KisiselBilgi_GunluklereVeYanitlaraDusmez()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var ayse = await EkleAsync(yetkili, Tam);
        await UcretVeDurumAsync(yetkili, ayse, "2026-11", 35_317.29m);
        var izlenen = yetkili with { Uygulama = uygulama };
        var bicim = await ZorunluAlaniOlanBicimAsync(yetkili);

        (await IndirAsync(izlenen, bicim, (ayse, Tam.HireDate))).EnsureSuccessStatusCode();
        HttpResponseMessage[] yanitlar =
        [
            await izlenen.GetirAsync($"dosyalar/personel?format={bicim}&year=2026&month=11"),
            await IndirAsync(izlenen, bicim, (ayse, new(2026, 11, 3))),
            await izlenen.GetirAsync("dosyalar/indirmeler"),
        ];

        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage(CultureInfo.InvariantCulture) + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(yanitlar.Select(y => y.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("[PayrollFileDownloads]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => y.Contains("1111111111") || y.Contains("0006100519") || y.Contains("35317") || y.Contains("35.317")
            || y.Contains("Deneme Mah")).Should().BeEmpty();
    }

    private static async Task<int> EkleAsync(FirmaTarafi yetkili, EmployeeCard kart) => (await Kisi.OkuAsync<EmployeeDto>(
        await yetkili.PostaAsync("personel", new { requestId = Guid.NewGuid(), employee = kart }))).Id;

    private static async Task UcretVeDurumAsync(FirmaTarafi yetkili, int personel, string ay, decimal ucret)
    {
        await YazAsync($"ucretler/{ay}-01", new { amount = ucret, basis = WageBasis.Net });
        await YazAsync($"sigorta-durumu/{ay}-01", new
        {
            values = new PayrollStatusValues(InsuranceStatus.FullCoverage, "05510", DisabilityDegree.None, true),
        });

        async Task YazAsync(string yol, object govde)
        {
            var icerik = System.Net.Http.Json.JsonContent.Create(govde, options: FirmaFiksturu.Json);
            var yanit = await yetkili.GonderAsync(HttpMethod.Put, $"personel/{personel}/{yol}", icerik);
            yanit.StatusCode.Should().Be(HttpStatusCode.NoContent, await yanit.Content.ReadAsStringAsync());
        }
    }

    private static Task<List<PayrollFileFormatDto>> BicimlerAsync(Kisi kisi) =>
        kisi.OkuAsync<List<PayrollFileFormatDto>>("dosyalar/bicimler");

    /// <summary>Çekirdek biçimlerin adını bilmez, bu testler de bilmez: istenen davranıştaki biçim listeden bulunur.</summary>
    private static async Task<string> ZorunluAlaniOlanBicimAsync(Kisi kisi) => (await BicimlerAsync(kisi)).Single(b => b.Code != "general").Code;

    private static async Task<string> ZorunsuzBicimAsync(Kisi kisi) => (await BicimlerAsync(kisi)).Single(b => b.Code == "general").Code;

    private static Task<List<PayrollFilePersonDto>> KisilerAsync(Kisi kisi, string bicim) =>
        kisi.OkuAsync<List<PayrollFilePersonDto>>($"dosyalar/personel?format={bicim}&year=2026&month=11");

    private static Task<PagedResult<PayrollFileDownloadDto>> KayitlarAsync(Kisi kisi) =>
        kisi.OkuAsync<PagedResult<PayrollFileDownloadDto>>("dosyalar/indirmeler");

    private static Task<HttpResponseMessage> IndirAsync(Kisi kisi, string bicim, params (int Personel, DateOnly? Giris)[] satirlar) =>
        kisi.PostaAsync("dosyalar/personel", new
        {
            format = bicim, year = 2026, month = 11, people = satirlar.Select(s => new { employeeId = s.Personel, hireDate = s.Giris }),
        });

    private static List<object> Oku(byte[] dosya)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var okuyucu = ExcelReaderFactory.CreateReader(new MemoryStream(dosya));
        var hucreler = new List<object>();
        while (okuyucu.Read())
        {
            hucreler.AddRange(Enumerable.Range(0, okuyucu.FieldCount).Select(okuyucu.GetValue).Where(deger => deger is not null));
        }

        return hucreler;
    }
}
