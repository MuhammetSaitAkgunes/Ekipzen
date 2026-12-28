using System.Net;
using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.PayrollFiles;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kapanis;
using Ekipzen.Tests.Integration.Kimlik;
using Ekipzen.Tests.Integration.Puantaj;
using ExcelDataReader;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Dosya;

/// <summary>Kapanmış ayın dosyası; gerçek kapanış, erişim kapısı ve SQL Server. Kişiler ve tutarlar uydurmadır.</summary>
public sealed class PuantajDosyasiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Tc = "11111111110";

    /// <summary>Kabul ölçütü: kapanmamış ya da yeniden açılmış ayın dosyası yoktur, izi de kalmaz.</summary>
    [Fact]
    public async Task KapaliOlmayanAy_DosyaVermez()
    {
        var ayse = await HazirAsync();
        foreach (var bicim in await BicimlerAsync(ayse))
        {
            (await BakAsync(ayse, bicim)).Should().BeEquivalentTo(new TimesheetFilePreviewDto(null, null, 0, []));
            await Kapanislar.ReddedilirAsync(IndirAsync(ayse, bicim, 1, (ayse.Izin.Personel, "2025-01-06")), HttpStatusCode.Conflict, "month_not_closed");
        }

        var ilk = await ayse.KapatAsync();
        await ayse.GeriAcAsync(ilk);
        await Kapanislar.ReddedilirAsync(
            IndirAsync(ayse, "general", ilk, (ayse.Izin.Personel, "2025-01-06")), HttpStatusCode.Conflict, "month_not_closed");

        (await ayse.KapatAsync()).Should().NotBe(ilk);
        await Kapanislar.ReddedilirAsync(
            IndirAsync(ayse, "general", ilk, (ayse.Izin.Personel, "2025-01-06")), HttpStatusCode.Conflict, "record_changed");
        (await KayitlarAsync(ayse)).Total.Should().Be(0);
    }

    /// <summary>
    /// Kabul ölçütü: dosya donmuş aydan çıkar. Kapanıştan sonra değişen ücret onu değiştirmez; TC ise karttan okunur,
    /// sonradan tamamlanınca dosya doğru TC'yle iner.
    /// </summary>
    [Fact]
    public async Task Dosya_DonmusAydanCikar_MusavirDeIndirir()
    {
        var ayse = await HazirAsync(tc: null);
        await ayse.Puantaj.YazAsync(Puantajlar.Eksik("2026-11-10"));
        await ayse.Puantaj.YazAsync(Puantajlar.Calisma("2026-11-12", 150));
        await ayse.Puantaj.YazAsync(Puantajlar.Yemek("2026-11-01", "2026-11-30", 24));
        var kapanis = await ayse.KapatAsync();
        var musavir = await ayse.MusavirAsync();
        var program = (await BicimlerAsync(ayse)).Single(b => b != "general");
        (await BakAsync(musavir, program)).People.Should().ContainSingle().Which.Missing.Should().Equal("TC kimlik no");
        await Kapanislar.ReddedilirAsync(
            IndirAsync(musavir, program, kapanis, (ayse.Izin.Personel, "2025-01-06")), HttpStatusCode.Conflict, "record_changed");

        await TcYazAsync(ayse);
        await Hesaplar.TamamAsync(ayse.Hesap.UcretYazAsync("2026-12", 99_999m));

        var liste = await BakAsync(musavir, program);
        (liste.ClosingId, liste.ClosedAtUtc!.Value.Kind).Should().Be((kapanis, DateTimeKind.Utc));
        liste.People.Should().ContainSingle().Which.Should().BeEquivalentTo(new PayrollFilePersonDto(
            ayse.Izin.Personel, "Ayşe", "Yılmaz", new(2025, 1, 6), null, true, [], []));
        foreach (var bicim in new[] { program, "general" })
        {
            var yanit = await IndirAsync(musavir, bicim, kapanis, (ayse.Izin.Personel, "2025-01-06"));

            yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
            yanit.Content.Headers.ContentDisposition!.FileNameStar.Should().StartWith("deneme-ltd-sti-puantaj-2026-11.xls");
            var satir = Oku(await yanit.Content.ReadAsByteArrayAsync()).Single(s => s.Contains(Tc));
            satir.Should().Contain([29d, 1d, "15", 2.5, 24d], "prim günü, eksik gün, nedeni, fazla çalışma saati ve yemek günü").And.NotContain(99_999d);
        }

        var kayitlar = (await KayitlarAsync(ayse)).Items;
        kayitlar.Should().HaveCount(2).And.OnlyContain(k => k.Kind == PayrollFileKind.Timesheet && k.RowCount == 1 && k.Month == new DateOnly(2026, 11, 1));
    }

    /// <summary>Kabul ölçütü: ay içinde çıkıp yeniden giren kişi iki satırdır; yazılmamış ücret ve durum uydurulmaz, söylenir.</summary>
    [Fact]
    public async Task AyniAyCikipGiren_IkiSatir_BosBilgiSoylenir()
    {
        var ayse = await HazirAsync();
        await ayse.CikipDonsunAsync("2026-11-10", "2026-11-16");
        var kapanis = await ayse.KapatAsync();

        var kisiler = (await BakAsync(ayse, "general")).People;

        kisiler.Select(k => (k.HireDate, k.TerminationDate, k.Notes.Count)).Should().Equal(
            (new(2025, 1, 6), new DateOnly(2026, 11, 10), 0), (new(2026, 11, 16), null, 2));
        kisiler[1].Notes.Should().Equal("Ücret yok ya da okunamıyor, boş gider.", "Sigorta ve vergi durumu yok ya da okunamıyor, boş gider.");
        var yanit = await IndirAsync(ayse, "general", kapanis, (ayse.Izin.Personel, "2025-01-06"), (ayse.Izin.Personel, "2026-11-16"));
        var satirlar = Oku(await yanit.Content.ReadAsByteArrayAsync()).Where(s => s.Contains(Tc)).ToList();
        satirlar.Select(s => (s[3], s[4], s[5], s[6])).Should().Equal(
            (new DateTime(2025, 1, 6), new DateTime(2026, 11, 10), "03 - Belirsiz süreli iş sözleşmesinin işçi tarafından feshi (istifa)", 10d),
            (new DateTime(2026, 11, 16), null, null, 15d));
        satirlar.Select(s => s.Contains(45_000d)).Should().Equal(true, false);
    }

    /// <summary>Kapanıştan sonra eklenen kişi donmuş ayda yoktur; dosyada olmadığı indirmeden önce söylenir.</summary>
    [Fact]
    public async Task KapanistanSonraEklenen_DosyadaYoktur_SayisiSoylenir()
    {
        var ayse = await HazirAsync();
        await ayse.KapatAsync();
        (await BakAsync(ayse, "general")).AddedLater.Should().Be(0);
        await ayse.Izin.PersonelEkleAsync("2026-11-05", "Burak");

        var liste = await BakAsync(ayse, "general");

        liste.AddedLater.Should().Be(1);
        liste.People.Select(k => k.FirstName).Should().Equal("Ayşe");
    }

    /// <summary>Kısmi süreli çalışanın prim günü kapanışta boştur; dosyada da boş kalır ve önceden söylenir.</summary>
    [Fact]
    public async Task KismiSureli_PrimGunuUydurulmaz()
    {
        var ayse = await HazirAsync();
        WorkDay[] yarimHafta = [.. Izinler.Hafta().Select(g => g.Kind == DayKind.Work ? g with { Minutes = 240 } : g)];
        (await ayse.Izin.KisiDuzeniYazAsync(Izinler.DuzenGunu, yarimHafta)).EnsureSuccessStatusCode();
        var kart = await ayse.Izin.KartAsync();
        (await ayse.Izin.KartiDuzeltAsync(kart, kart.Employee with { WorkType = Domain.Personnel.WorkType.PartTime })).EnsureSuccessStatusCode();
        await ayse.KapatAsync();

        foreach (var bicim in await BicimlerAsync(ayse))
        {
            (await BakAsync(ayse, bicim)).People.Single().Notes.Should().ContainMatch("Kısmi süreli çalışanın prim günü hesaplanmaz*");
        }
    }

    /// <summary>Kayıt yazılamıyorsa dosya verilmez.</summary>
    [Fact]
    public async Task KayitYazilamazsa_DosyaVerilmez()
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(
            o => o.AddInterceptors(new KomutuDegistiren("INSERT INTO [PayrollFileDownloads]", "SELECT 1/0"))));
        var ayse = await HazirAsync();
        var kapanis = await ayse.KapatAsync();

        var yanit = await IndirAsync(ayse.Uygulamada(uygulama), "general", kapanis, (ayse.Izin.Personel, "2025-01-06"));

        yanit.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await yanit.Content.ReadAsStringAsync()).Should().NotContain(Tc).And.NotContain("45000");
    }

    private async Task<Kapanislar> HazirAsync(string? tc = Tc)
    {
        var ayse = await Kapanislar.HazirAsync(fikstur);
        if (tc is not null)
        {
            await TcYazAsync(ayse);
        }

        return ayse;
    }

    private static async Task TcYazAsync(Kapanislar kisi)
    {
        var kart = await kisi.Izin.KartAsync();
        (await kisi.Izin.KartiDuzeltAsync(kart, kart.Employee with { NationalId = Tc })).EnsureSuccessStatusCode();
    }

    private static async Task<string[]> BicimlerAsync(Kapanislar kisi) => [.. (await Izinler.OkuAsync<List<PayrollFileFormatDto>>(
        await kisi.Puantaj.GonderAsync(HttpMethod.Get, $"{kisi.Puantaj.FirmaAdresi}/dosyalar/bicimler"))).Select(b => b.Code)];

    private static async Task<TimesheetFilePreviewDto> BakAsync(Kapanislar kisi, string bicim) => await Izinler.OkuAsync<TimesheetFilePreviewDto>(
        await kisi.Puantaj.GonderAsync(HttpMethod.Get, $"{kisi.Puantaj.FirmaAdresi}/dosyalar/puantaj?format={bicim}&year=2026&month=11"));

    private static async Task<PagedResult<PayrollFileDownloadDto>> KayitlarAsync(Kapanislar kisi) =>
        await Izinler.OkuAsync<PagedResult<PayrollFileDownloadDto>>(
            await kisi.Puantaj.GonderAsync(HttpMethod.Get, $"{kisi.Puantaj.FirmaAdresi}/dosyalar/indirmeler"));

    private static Task<HttpResponseMessage> IndirAsync(
        Kapanislar kisi, string bicim, int kapanis, params (int Personel, string Giris)[] satirlar) => kisi.Puantaj.GonderAsync(
        HttpMethod.Post, $"{kisi.Puantaj.FirmaAdresi}/dosyalar/puantaj", new
        {
            format = bicim, year = 2026, month = 11, closingId = kapanis,
            people = satirlar.Select(s => new { employeeId = s.Personel, hireDate = s.Giris }),
        });

    /// <summary>İlk sayfanın satırları.</summary>
    private static List<object?[]> Oku(byte[] dosya)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var okuyucu = ExcelReaderFactory.CreateReader(new MemoryStream(dosya));
        var satirlar = new List<object?[]>();
        while (okuyucu.Read())
        {
            satirlar.Add([.. Enumerable.Range(0, okuyucu.FieldCount).Select(okuyucu.GetValue)]);
        }

        return satirlar;
    }
}
