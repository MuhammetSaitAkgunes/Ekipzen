using System.Net;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Infrastructure.Spreadsheets;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Kapanis.Kapanislar;

namespace Ekipzen.Tests.Integration.Bordro;

/// <summary>Müşavirin programındaki tutarların dosyayla gelmesi. Hiçbir programın biçimi varsayılmaz.</summary>
public sealed class DokumDosyasiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Tc = "10000000146";

    [Fact]
    public async Task Sablon_AyinKisileriyleGelir_DoldurulupGeriYuklenir()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        await yetkili.PersonelAsync("Burak");
        await yetkili.PersonelAsync("Sonraki", "2026-12-01", new MonthlyPayValues());
        await yetkili.Kapanis.KapatAsync();
        var yanit = await yetkili.SablonAsync();
        yanit.Content.Headers.ContentDisposition!.FileNameStar.Should().Be("bordro-karsilastirma-2026-11.xlsx");

        var bos = await yetkili.DosyaYukleAsync(await yanit.Content.ReadAsByteArrayAsync());

        await ReddedilirAsync(Task.FromResult(bos), HttpStatusCode.BadRequest);
        var ayse = (await yetkili.KisiAsync()).Payslips.Single().Amounts!;
        var rapor = await OkuAsync<ExternalImportReport>(await yetkili.DosyaYukleAsync(Dosya(
            ["Personel no", "Ad soyad", "Net ödenen", "Brüt kazanç"], [yetkili.Personel, "AYŞE YILMAZ", ayse.AmountPayable, "45.000,00"])));
        rapor.Should().BeEquivalentTo(new ExternalImportReport(1, [], [], [], MonthStated: false));
        (await yetkili.AyAsync()).People.Select(k => (k.FirstName, k.Comparison)).Should().BeEquivalentTo(
            [("Ayşe", ComparisonState.Matches), ("Burak", ComparisonState.NotEntered)]);
    }

    /// <summary>Kabul ölçütü: kimin olduğu kesin bilinmeyen satır kimseye yazılmaz, sağlam satırlar yazılır.</summary>
    [Fact]
    public async Task KimeAitOlduguBilinmeyenSatir_Yazilmaz_NedeniSoylenir()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var kart = await yetkili.Kapanis.Izin.KartAsync();
        (await yetkili.Kapanis.Izin.KartiDuzeltAsync(kart, kart.Employee with { NationalId = Tc })).EnsureSuccessStatusCode();
        var burak = await yetkili.PersonelAsync("Burak");
        await yetkili.Kapanis.KapatAsync();

        var rapor = await OkuAsync<ExternalImportReport>(await yetkili.DosyaYukleAsync(Dosya(
            ["TC Kimlik No", "Personel No", "Ad Soyad", "Brüt", "Net"],
            [Tc, 9_999, "Yazımı Farklı", 45_000m, null],
            [Tc, null, null, 1m, null],
            [null, burak.Personel, "Başka Biri", 1m, null],
            [null, burak.Personel, null, 1m, null],
            [null, burak.Personel, "***", 1m, null],
            ["10000000078", null, null, 1m, null],
            [null, burak.Personel, "Burak Yılmaz", "45000.50", null],
            [null, burak.Personel, "Burak Yılmaz", null, null])));

        rapor.Saved.Should().Be(1);
        rapor.Warnings.Should().ContainSingle("TC tutuyor, ad kimsenin değil: yazılır ama söylenir").Which.Row.Should().Be(2);
        rapor.Problems.Select(p => p.Row).Should().Equal(3, 4, 5, 6, 7, 8);
        (await yetkili.KisiAsync()).External.Amounts.Should().Equal(new ExternalAmount(StatementLine.GrossPay, 45_000m));
        (await burak.KisiAsync()).External.Amounts.Should().BeEmpty();
    }

    /// <summary>Kaymış bir TC sütunu tutarı başkasına yazdırırdı: ad ayın başka bir kişisininse satır kimseye yazılmaz.</summary>
    [Theory]
    [InlineData("BURAK YILMAZ", 0, 1, 0)]
    [InlineData("AYSE YILMAZ", 1, 0, 0)]
    [InlineData("Ayşe Yılmaz Demir", 1, 0, 1)]
    public async Task TcIleAd_AyriKisileriGosteriyorsa_Yazilmaz(string ad, int yazilan, int sorun, int uyari)
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var kart = await yetkili.Kapanis.Izin.KartAsync();
        (await yetkili.Kapanis.Izin.KartiDuzeltAsync(kart, kart.Employee with { NationalId = Tc })).EnsureSuccessStatusCode();
        await yetkili.PersonelAsync("Burak");
        await yetkili.Kapanis.KapatAsync();

        var rapor = await OkuAsync<ExternalImportReport>(await yetkili.DosyaYukleAsync(Dosya(["TC", "Ad Soyad", "Net"], [Tc, ad, 1m])));

        (rapor.Saved, rapor.Problems.Count, rapor.Warnings.Count).Should().Be((yazilan, sorun, uyari));
        (await yetkili.KisiAsync()).External.Amounts.Should().HaveCount(yazilan);
    }

    [Fact]
    public async Task TaninmayanDosya_AcikVeOnayliAy_Reddedilir()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var gecerli = Dosya(["Personel no", "Ad soyad", "Net"], [yetkili.Personel, "Ayşe Yılmaz", 1m]);
        await ReddedilirAsync(yetkili.DosyaYukleAsync(gecerli), HttpStatusCode.Conflict, "month_not_closed");
        await ReddedilirAsync(yetkili.SablonAsync(), HttpStatusCode.Conflict, "month_not_closed");
        await yetkili.Kapanis.KapatAsync();
        await ReddedilirAsync(yetkili.DosyaYukleAsync([1, 2, 3]), HttpStatusCode.BadRequest);
        await ReddedilirAsync(yetkili.DosyaYukleAsync([]), HttpStatusCode.BadRequest);
        await ReddedilirAsync(yetkili.DosyaYukleAsync(Dosya(["Personel no", "Ad soyad"], [1, "Ayşe Yılmaz"])), HttpStatusCode.BadRequest);
        await ReddedilirAsync(yetkili.DosyaYukleAsync(Dosya(["Personel no", "Net"], [yetkili.Personel, 1m])), HttpStatusCode.BadRequest);

        await (await yetkili.MusavirAsync()).OnaylaAsync();
        await ReddedilirAsync(yetkili.DosyaYukleAsync(gecerli), HttpStatusCode.Conflict, "payroll_approved");
    }

    /// <summary>
    /// Kabul ölçütü: ücret, icra ve girdiler veritabanında şifrelidir; bütün düzeyler açık günlükte ve hata yanıtlarında
    /// görünmez.
    /// </summary>
    [Fact]
    public async Task Tutarlar_Sifreli_GunlugeVeHataYanitinaDusmez()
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
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync() with { Uygulama = uygulama };
        (yetkili, musavir) = (new(yetkili.Kapanis.Uygulamada(uygulama)), new(musavir.Kapanis.Uygulamada(uygulama)));
        var girdi = Bordrolar.Matrah with { Bonus = 6_161.61m, OtherDeductions = 717.71m };

        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(girdi, surum: (await yetkili.KisiAsync()).Entry.Version));
        await Hesaplar.TamamAsync(yetkili.DokumYazAsync([new(StatementLine.NetPay, 81_818.18m)]));
        HttpResponseMessage[] hatalar =
        [
            await yetkili.GirdiYazAsync(girdi), await yetkili.GirdiYazAsync(girdi with { Bonus = 6_161.611m }),
            await yetkili.DokumYazAsync([new(StatementLine.NetPay, -81_818.18m)]),
            await yetkili.DosyaYukleAsync(Dosya(["Net"], [81_818.18m])),
        ];
        var ozet = (await musavir.AyAsync()).Fingerprint!;
        var onay = await musavir.OnaylaAsync();
        (await calisan.BordromDeneAsync()).EnsureSuccessStatusCode();
        var tutar = (await yetkili.KisiAsync()).Payslips.Single().Amounts!;
        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onay, "Gizli gerekçe metni"));
        hatalar.Select(h => (int)h.StatusCode).Should().Equal(204, 400, 400, 400);

        string[] gizliler =
        [
            .. new[] { 6_161.61m, 717.71m, 81_818.18m, 382_500m, 280_755m, tutar.AmountPayable, tutar.IncomeTax }
                .SelectMany(t => new[] { FormattableString.Invariant($"{t:0.00}"), $"{t:0.00}".Replace('.', ',') }),
            "Gizli gerekçe", ozet,
        ];
        var yazilanlar = gunluk.Olaylar.Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync()))).ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [ApprovedPayslips]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();
        foreach (var tablo in new[] { "MonthlyPayRecords", "ApprovedPayrolls", "ApprovedPayslips" })
        {
            (await TestSunucusu.OkuAsync<string>(yetkili.Kapanis.Veritabani, $"SELECT (SELECT * FROM {tablo} FOR JSON PATH)"))
                .Should().Contain("Protected").And.NotContainAny(gizliler);
        }
    }

    private static byte[] Dosya(string[] basliklar, params object?[][] satirlar) => XlsxWriter.Write(new OutputSheet("Döküm",
    [
        [.. basliklar.Select(OutputCell.Header)],
        .. satirlar.Select(IReadOnlyList<OutputCell> (satir) =>
        [
            .. satir.Select(deger => deger switch
            {
                int sayi => OutputCell.Of(sayi),
                decimal tutar => OutputCell.Amount(tutar),
                _ => OutputCell.Of((string?)deger),
            }),
        ]),
    ]));
}
