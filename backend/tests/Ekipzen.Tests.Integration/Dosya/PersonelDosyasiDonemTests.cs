using System.Net;
using System.Text;
using Ekipzen.Domain.Payroll;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kapanis;
using ExcelDataReader;
using FluentAssertions;

namespace Ekipzen.Tests.Integration.Dosya;

/// <summary>Aynı ay çıkıp yeniden girenin satırları birbirinin bilgisini taşımaz.</summary>
public sealed class PersonelDosyasiDonemTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    [Fact]
    public async Task IkiDonem_HerSatirKendiGoreviVeDurumuyla_AyinIlkGunuCikanDaListede()
    {
        var ayse = await Kapanislar.HazirAsync(fikstur);
        var kart = await ayse.Izin.KartAsync();
        (await ayse.Izin.KartiDuzeltAsync(kart, kart.Employee with { JobTitle = "Eski görev", OccupationCode = "2411.05" })).EnsureSuccessStatusCode();
        await ayse.CikipDonsunAsync("2026-11-01", "2026-11-16");
        await Hesaplar.TamamAsync(ayse.DurumYazAsync("2026-11-16", Kapanislar.Durum with { Disability = DisabilityDegree.Second }));
        kart = await ayse.Izin.KartAsync();
        (await ayse.Izin.KartiDuzeltAsync(kart, kart.Employee with { JobTitle = "Yeni görev", OccupationCode = "3313.03" })).EnsureSuccessStatusCode();

        var yanit = await ayse.Puantaj.GonderAsync(HttpMethod.Post, $"{ayse.Puantaj.FirmaAdresi}/dosyalar/personel", new
        {
            format = "general", year = 2026, month = 11,
            people = new[] { "2025-01-06", "2026-11-16" }.Select(giris => new { employeeId = ayse.Izin.Personel, hireDate = giris }),
        });

        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var okuyucu = ExcelReaderFactory.CreateReader(new MemoryStream(await yanit.Content.ReadAsByteArrayAsync()));
        var satirlar = new List<object?[]>();
        while (okuyucu.Read())
        {
            satirlar.Add([.. Enumerable.Range(0, okuyucu.FieldCount).Select(okuyucu.GetValue)]);
        }

        int Sutun(string baslik) => Array.IndexOf(satirlar[1], baslik);
        satirlar.Skip(2).Select(s => (s[Sutun("Görev")], s[Sutun("SGK meslek kodu")], s[Sutun("Engellilik derecesi")])).Should().Equal(
            ("Eski görev", "2411.05", "Yok"), ("Yeni görev", "3313.03", "2. derece"));
    }
}
