using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.PayrollFiles.General;
using FluentAssertions;
using static Ekipzen.Tests.Unit.Dosya.DosyaKisileri;

namespace Ekipzen.Tests.Unit.Dosya;

/// <summary>Hiçbir programa bağlı olmayan Excel: sütun başlığıyla değeri birlikte okunur.</summary>
public sealed class GenelExcelTests
{
    private static readonly GeneralFormat Genel = new();

    [Fact]
    public void PersonelSayfasi_KartinHepsiniOkunurAdlarlaYazar()
    {
        var kart = Ayse with { TerminationDate = new(2026, 11, 20), TerminationReason = "03", Department = "Muhasebe" };
        var bos = new EmployeeFileRow { EmployeeId = 2, Card = new() { FirstName = "Ali", LastName = "Kaya", HireDate = Ayse.HireDate } };

        var sayfa = OkunanSayfa.Oku(Genel.Write(new EmployeeFileData(FirmaAdi, Kasim, [PersonelSatiri(kart), bos]))).Should().ContainSingle().Which;

        sayfa[0, 0].Should().Be("Örnek Gıda A.Ş. · Kasım 2026");
        Satir(sayfa, 2).Should().Equal(new Dictionary<string, object?>
        {
            ["Ad"] = "Ayşe", ["Soyad"] = "Yılmaz", ["TC kimlik no"] = "11111111110", ["İşe giriş"] = new DateTime(2026, 11, 2),
            ["Son çalışma günü"] = new DateTime(2026, 11, 20),
            ["SGK ayrılış nedeni"] = "03 - Belirsiz süreli iş sözleşmesinin işçi tarafından feshi (istifa)",
            ["Aylık ücret"] = 35_300d, ["Net/brüt"] = "Net", ["Doğum tarihi"] = new DateTime(1990, 5, 17), ["Cinsiyet"] = "Kadın",
            ["Öğrenim durumu"] = "Yüksekokul", ["Görev"] = "Muhasebe elemanı", ["Bölüm"] = "Muhasebe", ["SGK meslek kodu"] = "3313.03",
            ["Sözleşme türü"] = "Belirsiz süreli", ["Çalışma şekli"] = "Tam zamanlı", ["Sigorta durumu"] = "Tüm sigorta kolları",
            ["Teşvik kanun no"] = "05510 - İşveren payında puan indirimi (5510 md. 81/1-ı)", ["Engellilik derecesi"] = "Yok",
            ["Asgari ücret vergi istisnası bu işyerinde"] = "Evet", ["IBAN"] = "TR330006100519786457841326", ["Telefon"] = "0555 000 00 00",
            ["E-posta"] = "ayse@ornek.test", ["Adres"] = "Deneme Mah. 1. Sok. No: 2, İzmit",
            ["SGK sicil no"] = "11111111110", ["Banka"] = "Örnek Banka", ["Banka şubesi"] = "0123", ["Hesap no"] = "00123456",
        });
        Satir(sayfa, 3).Values.Count(deger => deger is not null).Should().Be(3, "eksik bilgi boş görünür, uydurulmaz");
        Genel.Check(bos).Should().BeEquivalentTo(
            new FileRowCheck([], ["TC kimlik no girilmemiş, boş gider.", "Ücret yok ya da okunamıyor, boş gider.", "Sigorta ve vergi durumu yok ya da okunamıyor, boş gider."]),
            "genel Excel hiçbir alanı zorunlu tutmaz ama boş gideni söyler");
    }

    /// <summary>Kabul ölçütü: başka program kullanan müşavir girişi buradan yapabilir; toplamlar ve günler ayrı sayfadadır.</summary>
    [Fact]
    public void AySayfalari_ToplamlariVeGunleriYazar()
    {
        var satir = PuantajSatiri(Kasim, toplam: t => t with
            {
                OvertimeMinutes = 150, ExtraHoursMinutes = 60, RestDayWorkDays = 1, RestDayWorkMinutes = 300, HolidayWorkDays = 1,
                HolidayWorkHalfDays = 1, HolidayWorkMinutes = 240, MealDays = 18,
            },
            gunler: [Eksik(9, "sick"), Eksik(10, "absent"), new(new(2026, 11, 3), TimesheetDayKind.AnnualLeave)]);

        var sayfalar = OkunanSayfa.Oku(Genel.Write(new TimesheetFileData(FirmaAdi, Kasim, [satir])));

        sayfalar.Select(s => s.Ad).Should().Equal("Ay toplamları", "Günler", "Ek kazançlar", "Açıklama");
        Satir(sayfalar[0], 2).Should().Contain(new Dictionary<string, object?>
        {
            ["Ad"] = "Ayşe", ["TC kimlik no"] = "11111111110", ["İşe giriş"] = new DateTime(2025, 1, 6), ["Son çalışma günü"] = null,
            ["Prim günü"] = 28d, ["Çalışılan gün"] = 18d, ["Hafta tatili"] = 5d, ["Çalışılmayan gün"] = 4d, ["Resmî tatil"] = 0d,
            ["Yıllık izin"] = 1d, ["Diğer ücretli izin"] = 0d, ["Eksik gün"] = 2d, ["Eksik gün nedenleri"] = "1 gün İstirahat, 1 gün Devamsızlık",
            ["SGK eksik gün kodu"] = "12", ["Fazla çalışma (saat)"] = 2.5, ["Fazla süreli çalışma (saat)"] = 1d,
            ["Hafta tatilinde çalışma (gün)"] = 1d, ["Hafta tatilinde çalışma (saat)"] = 5d, ["Resmî tatilde çalışma (gün)"] = 0.5,
            ["Resmî tatilde çalışma (saat)"] = 4d, ["Yemek günü"] = 18d, ["Aylık ücret"] = 35_300d, ["Net/brüt"] = "Net",
            ["Sigorta durumu"] = "Tüm sigorta kolları",
        });
        sayfalar[1].Satirlar[1][5..8].Should().Equal("1 Paz", "2 Pzt", "3 Sal");
        sayfalar[1].Satirlar[2][5..16].Should().Equal("HT", "Ç", "Yİ", "Ç", "Ç", "Ç", "BG", "HT", "EG", "EG", "Ç");
        sayfalar[1].Satirlar[2].Should().HaveCount(35);
        sayfalar[3].Satirlar.Select(s => s[0]).Should().Contain(["Ç", "YT", "RT", "HT", "BG", "Yİ", "Üİ", "EG", "-"]);
    }

    /// <summary>Firmanın kendi oranı ve tutarı; bulunamayan sayı boş kalır, nedeni indirmeden önce söylenir.</summary>
    [Fact]
    public void EkKazancSayfasi_UygulananOraniVeTutariYazar_BulunamayaniBosBirakir()
    {
        var satir = PuantajSatiri(Kasim, toplam: t => t with { PremiumDays = null, RestWorkExcessMinutes = 180 }) with
        {
            ExtraPay =
            [
                new(new(PayItem.Overtime, 2m, PayRateSource.Company), 2.5m, 784.44m),
                new(new(PayItem.HolidayWork, 1m, PayRateSource.Law), 0.5m, null),
                new(new(PayItem.DailyMeal, 240m, PayRateSource.Employee), 20m, 4_800m),
            ],
        };

        var sayfalar = OkunanSayfa.Oku(Genel.Write(new TimesheetFileData(FirmaAdi, Kasim, [satir])));

        sayfalar[2].Satirlar[1][5..].Should().Equal(
            "Kalem", "Miktar", "Birim", "Uygulanan oran ya da tutar", "Neyin katı", "Kaynağı", "Tutar");
        sayfalar[2].Satirlar[2][..12].Should().Equal(
            "Ayşe", "Yılmaz", "11111111110", new DateTime(2025, 1, 6), null, "Fazla çalışma", 2.5, "saat", 2d, "Saat ücreti", "Firma kuralı", 784.44);
        sayfalar[2].Satirlar[3][5..].Should().Equal("Resmî tatilde çalışma", 0.5, "gün", 1d, "Günlük ücret", "Yasal değer", null);
        sayfalar[2].Satirlar[4][5..].Should().Equal("Yemek (KDV hariç)", 20d, "gün", 240d, null, "Kişi kuralı", 4_800d);
        Satir(sayfalar[0], 2)["Prim günü"].Should().BeNull();
        Genel.Check(satir).Notes.Should().Equal(
            "Kısmi süreli çalışanın prim günü hesaplanmaz, boş gider.",
            "Tatil çalışmasının günlük süreyi aşan kısmı fazla çalışma yazılmamış; ek kazançta yoktur.",
            "Ek kazancın tutarı hesaplanamadı; miktarı ve oranı yazılır, tutarı boş gider.");
        Genel.Check(PersonelSatiri(Ayse with { TerminationDate = new(2026, 11, 20) }) with { Status = new(null, null, null, null) })
            .Notes.Should().Equal(
                "Sigorta durumu girilmemiş, boş gider.", "Teşvik kanun no girilmemiş, boş gider.", "Engellilik derecesi girilmemiş, boş gider.",
                "Asgari ücret istisnası girilmemiş, boş gider.", "SGK ayrılış nedeni girilmemiş, boş gider.");
    }

    /// <summary>Satırlar günlüğe düşse de kişinin bilgisi düşmez.</summary>
    [Fact]
    public void Satirlar_MetneCevrilinceBilgiYazmaz()
    {
        var (kisi, ay) = (PersonelSatiri(), PuantajSatiri(Kasim));
        object[] hepsi =
        [
            kisi, ay, new EmployeeFileData(FirmaAdi, Kasim, [kisi]), new TimesheetFileData(FirmaAdi, Kasim, [ay]),
            new PayrollFile([1], "ornek.xls", "application/vnd.ms-excel"),
        ];

        hepsi.Select(nesne => nesne.ToString()).Should().Equal(
            "EmployeeFileRow 1", "TimesheetFileRow 1", "EmployeeFileData", "TimesheetFileData", "PayrollFile");
    }

    private static Dictionary<string, object?> Satir(OkunanSayfa sayfa, int satir) =>
        sayfa.Satirlar[1].Zip(sayfa.Satirlar[satir]).ToDictionary(hucre => (string)hucre.First!, hucre => hucre.Second);
}
