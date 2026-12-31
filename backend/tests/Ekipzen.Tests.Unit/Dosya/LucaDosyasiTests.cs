using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.PayrollFiles.Luca;
using FluentAssertions;
using static Ekipzen.Tests.Unit.Dosya.DosyaKisileri;

namespace Ekipzen.Tests.Unit.Dosya;

/// <summary>
/// Luca'nın iki dosyası, sütun sütun. Başlıklar 28.12.2026'da Luca'dan indirilen şablonlardan elle aktarıldı; kodun
/// kendi listesinden okunmaz.
/// </summary>
public sealed class LucaDosyasiTests
{
    private static readonly string[] PersonelBasliklari =
    [
        "Personelin Adı", "Personelin Soyadı", "Tc Kimlik Numarası", "Ücret", "Yıl", "Ay", "Nevi", "Net/Brüt", "İşe Giriş Tarihi",
        "Çıkış Tarihi", "SSK Çıkış Nedeni", "İşkur Çıkış Nedeni", "Öğrenim Durumu", "Cinsiyet", "İlk Soyadı", "Ünvanı",
        "Meslek Kodu/Sigor.Kodu", "Kanun No", "SSK Grup Kodu", "Sakatlık Durumu", "Vergi Kimlik Numarası ", "SSK Sicil No", "Anne Adı",
        "Baba Adı", "Doğum Yeri", "Doğum Tarihi", "Medeni Hali", "Kan Grubu", "Net Ödenecek Hesap Kodu", "Hesap No", "IBAN", "TEL", "CEP NO",
        "E-Posta Bilgileri", "Adres", "İl", "İlçe", "Geçmiş Gelir Vergisi Matrahı", "Fiş Toplamı", "Geçmiş İşyerinde Asg. Ücr. V. Mat.",
    ];

    private static readonly LucaFormat Luca = new();

    [Fact]
    public void PersonelDosyasi_SablonunYeriVeBasliklariyla_SutunSutunDolar()
    {
        var ayrilan = Ayse with
        {
            FirstName = "=Burak", NationalId = "22222222220", Gender = Gender.Male, EducationLevel = EducationLevel.Masters,
            Phone = "0262 000 00 00", TerminationDate = new DateOnly(2026, 11, 20), TerminationReason = "03",
        };
        var sayfa = OkunanSayfa.Oku(Luca.Write(new EmployeeFileData(FirmaAdi, Kasim,
        [
            PersonelSatiri(),
            PersonelSatiri(ayrilan) with
            {
                Wage = new WageTerms(45_601.86m, WageBasis.Gross),
                Status = new PayrollStatusValues(InsuranceStatus.FullCoverage, InsuranceIncentives.None, DisabilityDegree.Second, null),
            },
        ]))).Should().ContainSingle().Which;

        sayfa.Ad.Should().Be("Sheet1");
        sayfa[0, 0].Should().Be("LUCA Personel Giriş Şablonu");
        (sayfa[1, 3], sayfa[1, 34]).Should().Be(("Ücret Bilgileri", "Adres Bilgileri"));
        sayfa.Satirlar[2].Should().Equal(PersonelBasliklari);
        sayfa.Satirlar.Should().HaveCount(5);
        Dolu(3).Should().BeEquivalentTo(new Dictionary<string, object>
        {
            ["Personelin Adı"] = "Ayşe", ["Personelin Soyadı"] = "Yılmaz", ["Tc Kimlik Numarası"] = "11111111110", ["Ücret"] = 35_300d,
            ["Yıl"] = "2026", ["Ay"] = "Kasım", ["Nevi"] = "AY", ["Net/Brüt"] = "NET", ["İşe Giriş Tarihi"] = new DateTime(2026, 11, 2),
            ["Öğrenim Durumu"] = "Yüksekokul", ["Cinsiyet"] = "KADIN", ["Ünvanı"] = "Muhasebe elemanı", ["Meslek Kodu/Sigor.Kodu"] = "3313.03",
            ["Kanun No"] = "05510", ["Doğum Tarihi"] = new DateTime(1990, 5, 17), ["IBAN"] = "TR330006100519786457841326",
            ["SSK Sicil No"] = "11111111110", ["Hesap No"] = "00123456",
            ["CEP NO"] = "0555 000 00 00", ["E-Posta Bilgileri"] = "ayse@ornek.test", ["Adres"] = "Deneme Mah. 1. Sok. No: 2, İzmit",
        });
        Dolu(4).Should().Contain(new Dictionary<string, object>
        {
            ["Personelin Adı"] = "=Burak", ["Ücret"] = 45_601.86, ["Net/Brüt"] = "BRÜT", ["Çıkış Tarihi"] = new DateTime(2026, 11, 20),
            ["SSK Çıkış Nedeni"] = "03", ["Öğrenim Durumu"] = "Yüksek Lisans", ["Cinsiyet"] = "ERKEK", ["Sakatlık Durumu"] = "2.Derece",
            ["TEL"] = "0262 000 00 00",
        }).And.NotContainKeys("Kanun No", "CEP NO");

        Dictionary<string, object> Dolu(int satir) => PersonelBasliklari.Zip(sayfa.Satirlar[satir])
            .Where(hucre => hucre.Second is not null).ToDictionary(hucre => hucre.First, hucre => hucre.Second!);
    }

    /// <summary>Şablonda kırmızı olan sütunların hepsi ya her zaman doludur ya da eksiği indirmeden önce söylenir.</summary>
    [Fact]
    public void PersonelDosyasi_EksikZorunluAlaniSoyler()
    {
        Luca.Check(PersonelSatiri()).Should().BeEquivalentTo(new FileRowCheck([], []));

        Luca.Check(new EmployeeFileRow { EmployeeId = 1, Card = new() { FirstName = "Ali", LastName = "Kaya", HireDate = Ayse.HireDate } })
            .Should().BeEquivalentTo(new FileRowCheck(
                ["TC kimlik no", "Ücret (yok ya da okunamıyor)", "Öğrenim durumu", "Cinsiyet"],
                ["Sigorta ve vergi durumu yok ya da okunamıyor; kanun no ve engellilik derecesi boş gider."]));
        Luca.Check(PersonelSatiri() with { Status = Olagan with { Incentive = null, Disability = null } }).Notes.Should().Equal(
            ["Teşvik kanun no girilmemiş, boş gider.", "Engellilik derecesi girilmemiş, boş gider."], "\"teşvik yok\" da boş hücredir, karışmamalı");
        Luca.Check(PersonelSatiri(Ayse with { EducationLevel = EducationLevel.HigherEducation })).Missing
            .Should().Equal("Öğrenim durumu: yüksekokul mu, üniversite mi seçilmeli");
        Luca.Check(PersonelSatiri(Ayse with { TerminationDate = Ayse.HireDate }) with { Status = Olagan with { Insurance = InsuranceStatus.SupportPremium } })
            .Notes.Should().Equal(
                "Tüm sigorta kollarına tabi değil. SSK grubu dosyaya yazılmaz, programda seçin.", "Ayrılış nedeni girilmemiş, boş gider.");
    }

    /// <summary>Şablonun seçim listesindeki yazımlar; listede olmayan bir değer programda boş kalırdı.</summary>
    [Fact]
    public void PersonelDosyasi_SecimliSutunlar_SablonunYazimlariyla()
    {
        string[] ogrenimler =
        [
            "Okur yazar değil", "İlkokul", "Ortaokul", "Lise", "Yüksekokul", "Okuryazar", "Diğer", "Doktora", "Üniversite", "Yüksek Lisans",
            "Yüksek Lisans (Temel Bilimler)", "Üniversite (Temel Bilimler)", "Bilinmeyen",
        ];
        string[] aylar = ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];
        foreach (var duzey in Enum.GetValues<EducationLevel>().Except([EducationLevel.HigherEducation]))
        {
            ogrenimler.Should().Contain((string)Hucre(PersonelSatiri(Ayse with { EducationLevel = duzey }), Kasim, 12)!);
        }

        Hucre(PersonelSatiri(Ayse with { EducationLevel = EducationLevel.HigherEducation }), Kasim, 12).Should().BeNull("hangisi olduğu bilinmiyor");
        Enumerable.Range(1, 12).Select(ay => Hucre(PersonelSatiri(), new TimesheetMonth(2026, ay), 5)).Should().Equal(aylar);

        static object? Hucre(EmployeeFileRow satir, TimesheetMonth ay, int sutun) =>
            OkunanSayfa.Oku(Luca.Write(new EmployeeFileData(FirmaAdi, ay, [satir])))[0][3, sutun];
    }

    [Fact]
    public void PuantajDosyasi_SablonunYeriVeBasliklariyla()
    {
        var sayfa = OkunanSayfa.Oku(Luca.Write(new TimesheetFileData(FirmaAdi, Kasim, [PuantajSatiri(Kasim)])))[0];

        sayfa[0, 0].Should().BeOfType<string>().Which.Should().StartWith($"İşyeri:{FirmaAdi}").And.EndWith("    KASIM/2026 ayı Puantaj Listesi");
        (sayfa[2, 0], sayfa[2, 4], sayfa[2, 16], sayfa[2, 17], sayfa[3, 36], sayfa[3, 37], sayfa[4, 27], sayfa[5, 0]).Should().Be(
            ("Vergi Dairesi: ", "Vergi No: ", "N", "Normal", "O", "Gündüz Mesaisi", "Yarım Gün Hafta Tatili", "Merkez Adres: "));
        sayfa.Satirlar[6][36..68].Should().Equal(
            [
                "Toplam", null, null, null, null, "Eksik Gün Neden", "Fazla Mesai", "Gece Mesaisi", "Tatil Mesaisi", "Yol", "Yemek",
                "Aile", "Çocuk", "Evlenme", "Doğum", "Ölüm", "Askerlik", "Özel Sigorta", "Bireysel Emeklilik", "Prim", "İkramiye",
                "Kıdem Tazminatı", "İhbar Tazminatı", "Bayram", "Yakacak", "Huzur Hakkı", "Hayat Sigortası", "Avans", "icra",
                "Sendika", "Kesinti", "İMZA",
            ]);
        sayfa.Satirlar[7][..41].Should().Equal(
            ["SIRA", null, "T.C.", "GİRİŞ", "ÇIKIŞ", .. Enumerable.Range(1, 31).Select(gun => $"{gun}"), "Çal", "Ssk", "İzin", "Gün", "Eks"]);
        sayfa.Satirlar[8][..8].Should().Equal("NO", " ADI SOYADI", "KİMLİK NO", "TARİHİ", "TARİHİ", "Pz", "Pt", "Sa");
        sayfa.Satirlar[8][34..48].Should().Equal(
            ["Pt", null, "Gün", "Gün", "Gün", "Top", "Gün", null, "Saat", "Saat", "Gün", "Gün", "Gün", "Net"]);
        sayfa.Satirlar[8][47..67].Should().OnlyContain(birim => Equals(birim, "Net"));
        sayfa.Satirlar.Should().HaveCount(10, "veri onuncu satırdan başlar");
    }

    /// <summary>Her gün türünün harfi, toplamlar ve ek kazançlar.</summary>
    [Fact]
    public void PuantajDosyasi_GunleriVeToplamlariYazar()
    {
        var satir = PuantajSatiri(Kasim, toplam: t => t with
            {
                OvertimeMinutes = 150, RestDayWorkDays = 1, RestDayWorkMinutes = 300, HolidayWorkDays = 1, HolidayWorkHalfDays = 1, MealDays = 14, MealDaysEntered = true,
            },
            gunler:
            [
                new(new(2026, 11, 2), TimesheetDayKind.AnnualLeave), new(new(2026, 11, 3), TimesheetDayKind.PaidLeave),
                new(new(2026, 11, 4), TimesheetDayKind.Holiday), new(new(2026, 11, 5), TimesheetDayKind.HalfHoliday),
                Eksik(9, "sick"), Eksik(10, "sick"), Eksik(11, "absent"),
            ]);

        var kisi = Kisi(Kasim, satir);

        kisi[..5].Should().Equal(1d, "Ayşe Yılmaz", "11111111110", "06/01/2025", null);
        string.Concat(kisi[5..36]).Should().Be("HSİTKNHHRREFGHH".Replace("F", "N").Replace("G", "N") + "NNNNNHHNNNNNHHN-");
        kisi[36..47].Should().Equal(14.5, 27d, 1d, 30d, 3d, "12", 2.5, null, 1.5, null, 14d);
        kisi[47..].Should().OnlyContain(hucre => hucre == null, "yardım ve kesintiler Ekipzen'de yok");
    }

    [Theory]
    [InlineData("sick", "01")]
    [InlineData("absent", "15")]
    [InlineData("unpaid", "21")]
    [InlineData("other", null)]
    public void PuantajDosyasi_TekNedeninSgkNumarasi(string neden, string? numara)
    {
        var satir = PuantajSatiri(Kasim, gunler: [Eksik(9, neden)]);

        Kisi(Kasim, satir)[41].Should().Be(numara);
        Luca.Check(satir).Notes.Should().HaveCount(numara is null ? 1 : 0, "yazılamayan kod söylenir");
    }

    /// <summary>Prim günü kapanan aydan yazılır; şablonun kendi formülü tam çalışılan şubatta 28 bulurdu.</summary>
    [Theory]
    [InlineData(2026, 11, 0, 30, 30)]
    [InlineData(2026, 12, 0, 30, 31)]
    [InlineData(2026, 2, 0, 30, 28)]
    public void PuantajDosyasi_TamAydaPrimGunuOtuzdur(int yil, int ay, int eksik, int prim, int toplam)
    {
        var kisi = Kisi(new(yil, ay), PuantajSatiri(new(yil, ay)));

        (kisi[37], kisi[39], kisi[40], kisi[41]).Should().Be(((double)prim, (double)toplam, (double)eksik, null));
    }

    /// <summary>Kabul ölçütü: aynı ay çıkıp yeniden giren kişi iki satırdır; öteki dönemin günleri çizgidir, boş değil.</summary>
    [Fact]
    public void PuantajDosyasi_AyniAyIkiDonem_IkiSatir()
    {
        var ilk = PuantajSatiri(Kasim, Ayse with { HireDate = new(2025, 1, 6), TerminationDate = new(2026, 11, 10), TerminationReason = "03" });
        var ikinci = PuantajSatiri(Kasim, Ayse with { HireDate = new(2026, 11, 16) });

        var satirlar = OkunanSayfa.Oku(Luca.Write(new TimesheetFileData(FirmaAdi, Kasim, [ilk, ikinci])))[0].Satirlar[9..];

        satirlar.Select(s => (s[0], s[3], s[4], s[39])).Should().Equal(
            (1d, "06/01/2025", "10/11/2026", 10d), (2d, "16/11/2026", null, 15d));
        string.Concat(satirlar[0][5..36]).Should().Be("HNNNNNHHNN---------------------");
        string.Concat(satirlar[1][5..36]).Should().Be("---------------NNNNNHHNNNNNHHN-");
    }

    [Fact]
    public void PuantajDosyasi_SigmayanlariSoyler_BelirsizGunuYazmaz()
    {
        var satir = PuantajSatiri(Kasim, Ayse with { HireDate = new(2025, 1, 6), NationalId = null }, t => t with
        {
            ExtraHoursMinutes = 90, RestDayWorkDays = 1, HolidayWorkDays = 1, RestWorkExcessMinutes = 180, PremiumDays = null, IsPartTime = true,
            MealDays = 21, MealDaysEntered = false,
        });

        Luca.Check(satir).Should().BeEquivalentTo(new FileRowCheck(["TC kimlik no"],
        [
            "1,5 saat fazla süreli çalışma dosyada yer almaz, programda girin.",
            "Hafta tatili ve resmî tatil çalışması tek sütunda toplandı; oranları farklıysa programda ayırın.",
            "Tatil çalışmasının günlük süreyi aşan kısmı dosyada yer almaz, programda girin.",
            "Yemek günü yazılmamış, boş gider.",
            "Kısmi süreli çalışanın prim günü hesaplanmaz; boş gider, programda girin.",
        ]));
        Kisi(Kasim, satir)[46].Should().BeNull("yazılmamış yemek günü yerine çalışılan gün gitmez");
        Kisi(Kasim, satir)[37].Should().BeNull("kapanışta bulunamayan sayı dosyada uydurulmaz");
        FluentActions.Invoking(() => Kisi(Kasim, PuantajSatiri(Kasim, gunler: new TimesheetDay(new(2026, 11, 3), TimesheetDayKind.Unknown))))
            .Should().Throw<InvalidOperationException>();
    }

    private static object?[] Kisi(TimesheetMonth ay, TimesheetFileRow satir) =>
        OkunanSayfa.Oku(Luca.Write(new TimesheetFileData(FirmaAdi, ay, [satir])))[0].Satirlar[9];
}
