using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Infrastructure.Personnel.Import;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ekipzen.Tests.Unit.Personel.Aktarim;

/// <summary>Dosyanın okunması ve sınırları. Dosyalar gerçek Excel dosyasıdır, kişiler uydurma.</summary>
public sealed class ExcelOkumaTests
{
    private readonly ExcelFileReader _okuyucu = new(TimeProvider.System, NullLogger<ExcelFileReader>.Instance);

    [Fact]
    public void Hucreler_ExceldekiTuruyleOkunur()
    {
        var satir = Oku(DenemeDosyasi.Uret(
            ["Ayşe", 11111111110d, new DateTime(2026, 1, 5), null, true, XLError.NoValueAvailable, new TimeSpan(8, 30, 0), " "]))
            .Rows.Single();

        satir.Cells.Select(h => h.Kind).Should().Equal(
            CellKind.Text, CellKind.Number, CellKind.Date, CellKind.Empty, CellKind.Unusable, CellKind.Unusable, CellKind.Unusable);
        (satir[0].Text, satir[1].Number, satir[2].Date).Should().Be(("Ayşe", 11111111110d, new DateTime(2026, 1, 5)));
        satir[99].Kind.Should().Be(CellKind.Empty);
    }

    [Fact]
    public void BosSatirlarAtlanir_SatirNumarasiExceldekiGibiKalir()
    {
        var dosya = DenemeDosyasi.Uret(k =>
        {
            var sayfa = k.AddWorksheet("Personel");
            sayfa.Cell(3, 2).Value = "ilk";
            sayfa.Cell(5, 1).Style.Fill.BackgroundColor = XLColor.Red;
            sayfa.Cell(7, 1).Value = "son";
        });

        Oku(dosya).Rows.Select(s => s.Number).Should().Equal(3, 7);
    }

    /// <summary>Kabul ölçütü: formül çalıştırılmaz. Dosyada kayıtlı sonuç, formülün gerçek sonucundan farklı olsa da o okunur.</summary>
    [Fact]
    public void Formul_Calistirilmaz_DosyadakiSonucuOkunur()
    {
        var dosya = Degistir(DenemeDosyasi.Uret([1d]), "xl/worksheets/sheet1.xml", xml =>
            xml.Replace("<x:v>1</x:v>", "<x:f>1+1</x:f><x:v>7</x:v>"));

        Oku(dosya).Rows.Single()[0].Number.Should().Be(7);
    }

    [Fact]
    public void GizliSayfaGosterilmez_IstenenSayfaTekBasinaOkunur()
    {
        var dosya = DenemeDosyasi.Uret(k =>
        {
            DenemeDosyasi.Yaz(k.AddWorksheet("Ocak"), 1, ["a"]);
            DenemeDosyasi.Yaz(k.AddWorksheet("Gizli"), 1, ["b"]);
            DenemeDosyasi.Yaz(k.AddWorksheet("Şubat"), 1, ["c"]);
            k.Worksheet("Gizli").Hide();
        });

        _okuyucu.Read(dosya, 10).Select(s => s.Name).Should().Equal("Ocak", "Şubat");
        _okuyucu.Read(dosya, 10, "Şubat").Single().Rows.Single()[0].Text.Should().Be("c");
    }

    [Fact]
    public void SatirSiniri_AsilincaSoylenir()
    {
        var dosya = DenemeDosyasi.Uret(["1"], ["2"], ["3"]);

        _okuyucu.Read(dosya, 3).Single().HasMore.Should().BeFalse();
        var kesilen = _okuyucu.Read(dosya, 2).Single();
        (kesilen.Rows.Count, kesilen.HasMore).Should().Be((2, true));
    }

    /// <summary>Eski biçim: LibreOffice'in yazdığı .xls. Birçok program hâlâ bunu üretir.</summary>
    [Fact]
    public void EskiExcelBicimi_Okunur()
    {
        var sayfa = Oku(File.ReadAllBytes(Dosya("eski-bicim.xls")));

        sayfa.Rows[0].Cells.Select(h => h.Text).Should().Equal(DenemeDosyasi.Basliklar);
        var kisi = sayfa.Rows[1];
        (kisi[0].Text, kisi[1].Text, kisi[2].Number, kisi[3].Date).Should().Be(
            ("Şule", "Işık", 11111111110d, new DateTime(2026, 1, 5)));
    }

    [Fact]
    public void ParolaliDosya_NedeniyleReddedilir() =>
        Hata(File.ReadAllBytes(Dosya("parolali.xlsx"))).Should().StartWith("Dosya parolalı.");

    [Fact]
    public void ExcelOlmayanYaDaBozukDosya_AciklamaylaReddedilir()
    {
        var saglam = DenemeDosyasi.Uret(["Ayşe"]);
        byte[][] bozuklar =
        [
            Encoding.UTF8.GetBytes("<html><table><tr><td>Ayşe</td></tr></table></html>"),
            Encoding.UTF8.GetBytes("Ad;Soyad\nAyşe;Yılmaz"),
            [0],
            "PK"u8.ToArray(),
            saglam[..(saglam.Length / 2)],
            Zip(("word/document.xml", "<w/>")),
            Degistir(saglam, "xl/worksheets/sheet1.xml", xml => xml[..(xml.Length / 2)]),
            [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, .. new byte[600]],
        ];

        bozuklar.Select(Hata).Should().AllSatisfy(hata => hata.Should().StartWith("Dosya okunamadı."));
    }

    /// <summary>Dışarıdan dosya okutmaya ya da belleği şişirmeye yarayan XML bildirimi kabul edilmez.</summary>
    [Fact]
    public void XmlBildirimiTasiyanDosya_Reddedilir()
    {
        var dosya = Degistir(DenemeDosyasi.Uret(["Ayşe"]), "xl/sharedStrings.xml", xml =>
            xml.Insert(xml.IndexOf("?>", StringComparison.Ordinal) + 2, """<!DOCTYPE x [<!ENTITY a "b">]>"""));

        Hata(dosya).Should().StartWith("Dosya okunamadı.");
    }

    /// <summary>Kabul ölçütü: açılmış boyut sınırı. 26 MB'lık sıfır, zip içinde 30 KB tutar.</summary>
    [Fact]
    public void AcilincaCokBuyuyenDosya_Reddedilir()
    {
        var dosya = Zip(("xl/worksheets/sheet1.xml", new string('0', 26 * 1024 * 1024)));

        dosya.Length.Should().BeLessThan(100_000);
        Hata(dosya).Should().StartWith("Dosyanın içeriği çok büyük.");
    }

    /// <summary>
    /// Boş yerler de okunurken zaman alır; sınır olmasa bu 7 KB'lık dosya sunucuyu 16 saniye meşgul ederdi.
    /// Yalnız biçimi uzayan olağan liste ise okunur.
    /// </summary>
    [Fact]
    public void SonHucresineYazilmisDosya_OkunmadanReddedilir_UzunBicimliListeOkunur()
    {
        var genis = DenemeDosyasi.Uret(k => k.AddWorksheet("a").Cell(XLHelper.MaxRowNumber, XLHelper.MaxColumnNumber).Value = 1);
        var uzun = DenemeDosyasi.Uret(k =>
        {
            DenemeDosyasi.Yaz(k.AddWorksheet("a"), 1, DenemeDosyasi.Basliklar);
            k.Worksheet("a").Cell(XLHelper.MaxRowNumber, 20).Style.Fill.BackgroundColor = XLColor.Red;
        });

        Hata(genis).Should().StartWith("Dosyanın içeriği çok büyük.");
        Oku(uzun).Rows.Should().ContainSingle();
    }

    /// <summary>Bozuk .xls hiç sütunu olmayan milyarlarca satır bildirir; sınır olmasa okumak 12 saniye sürerdi.</summary>
    [Fact]
    public void SutunsuzMilyarSatirBildirenDosya_OkunmadanReddedilir() =>
        Hata(File.ReadAllBytes(Dosya("bozuk-satir-sayisi.xls"))).Should().StartWith("Dosyanın içeriği çok büyük.");

    /// <summary>
    /// 65 KB'lık dosya, 20 MB'a açılan tek sayfayı kırk kez gösterir. Saat gerçek değildir, her bakışta ilerler:
    /// sonuç bilgisayarın hızına bağlı kalmaz.
    /// </summary>
    [Fact]
    public void AyniBuyukSayfayiCokKezGosterenDosya_SuresiDoluncaBirakilir()
    {
        var saat = new IlerleyenSaat(TimeSpan.FromMilliseconds(10));
        var okuyucu = new ExcelFileReader(saat, NullLogger<ExcelFileReader>.Instance);

        FluentActions.Invoking(() => okuyucu.Read(AyniSayfaliDosya(1), 100)).Should().NotThrow();
        var ilkDosyadan = saat.Bakis;
        FluentActions.Invoking(() => okuyucu.Read(AyniSayfaliDosya(40), 100)).Should().Throw<ValidationException>()
            .Which.Errors.Single().ErrorMessage.Should().StartWith("Dosyayı okumak çok uzun sürdü.");

        // Beş saniye beş yüz bakıştır; dosyanın tamamı binlerce bakış ister.
        (saat.Bakis - ilkDosyadan).Should().BeInRange(500, 510);
    }

    [Fact]
    public void KisiVazgecince_OkumaYaridaKesilir()
    {
        using var vazgecme = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        FluentActions.Invoking(() => _okuyucu.Read(AyniSayfaliDosya(40), 100, cancellationToken: vazgecme.Token))
            .Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void AyniAdliIkiSayfa_AciklamaylaReddedilir()
    {
        var dosya = Degistir(
            DenemeDosyasi.Uret(k =>
            {
                DenemeDosyasi.Yaz(k.AddWorksheet("Ocak"), 1, ["a"]);
                DenemeDosyasi.Yaz(k.AddWorksheet("Subat"), 1, ["b"]);
            }),
            "xl/workbook.xml",
            xml => xml.Replace("\"Subat\"", "\"Ocak\""));

        Hata(dosya).Should().StartWith("Dosyada aynı adlı birden çok sayfa var.");
        FluentActions.Invoking(() => _okuyucu.Read(dosya, 100, "Ocak")).Should().Throw<ValidationException>();
    }

    [Fact]
    public void GizliSatir_OkunurVeIsaretlenir()
    {
        var dosya = DenemeDosyasi.Uret(k =>
        {
            var sayfa = k.AddWorksheet("Personel");
            DenemeDosyasi.Yaz(sayfa, 1, ["a"], ["b"], ["c"]);
            sayfa.Row(2).Hide();
            sayfa.Row(3).Height = 40;
        });

        Oku(dosya).Rows.Select(s => s.IsHidden).Should().Equal(false, true, false);
        Oku(File.ReadAllBytes(Dosya("eski-bicim.xls"))).Rows.Should().OnlyContain(s => !s.IsHidden);
    }

    [Fact]
    public void BozukYaDaCokUzunMetin_YalnizKendiHucresiniOkunamazYapar()
    {
        var satir = Oku(Degistir(DenemeDosyasi.Uret(["BOZUK", "Yılmaz"]), "xl/sharedStrings.xml", xml =>
            xml.Replace("BOZUK", "Ay_xFFFE_e"))).Rows.Single();

        satir.Cells.Select(h => h.Kind).Should().Equal(CellKind.Unusable, CellKind.Text);
        SheetCell.Of("Ay\ud800").Kind.Should().Be(CellKind.Unusable);
        SheetCell.Of("Deneme Mah.\r\nNo: 2\t").Kind.Should().Be(CellKind.Text, "hücrede satır sonu olağandır");
        SheetCell.Of(new string('a', 2001)).Kind.Should().Be(CellKind.Unusable);
    }

    private Sheet Oku(byte[] dosya) => _okuyucu.Read(dosya, 100).Single();

    private string Hata(byte[] dosya) =>
        FluentActions.Invoking(() => _okuyucu.Read(dosya, 100)).Should().Throw<ValidationException>()
            .Which.Errors.Should().ContainSingle(h => h.PropertyName == "File").Which.ErrorMessage;

    private static string Dosya(string ad) => Path.Combine(AppContext.BaseDirectory, "Personel", "Aktarim", "Dosyalar", ad);

    /// <summary>Her bakışta <paramref name="adim"/> kadar ilerler.</summary>
    private sealed class IlerleyenSaat(TimeSpan adim) : TimeProvider
    {
        public int Bakis { get; private set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => adim.Ticks * Bakis++;
    }

    private static byte[] AyniSayfaliDosya(int sayfa)
    {
        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string iliski = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        var sayfalar = string.Concat(Enumerable.Range(1, sayfa).Select(i => $"""<sheet name="S{i}" sheetId="{i}" r:id="s"/>"""));
        var satirlar = string.Concat(Enumerable.Repeat("<row><c><v>1</v></c></row>", 750_000));
        return Zip(
            ("xl/workbook.xml", $"""<workbook xmlns="{ns}" xmlns:r="{iliski}"><sheets>{sayfalar}</sheets></workbook>"""),
            ("xl/_rels/workbook.xml.rels", $"""
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="s" Type="{iliski}/worksheet" Target="worksheets/s.xml"/></Relationships>
                """),
            ("xl/worksheets/s.xml", $"""<worksheet xmlns="{ns}"><sheetData>{satirlar}</sheetData></worksheet>"""));
    }

    private static byte[] Zip(params (string Ad, string Icerik)[] girdiler)
    {
        using var bellek = new MemoryStream();
        using (var zip = new ZipArchive(bellek, ZipArchiveMode.Create))
        {
            foreach (var (ad, icerik) in girdiler)
            {
                using var yazici = new StreamWriter(zip.CreateEntry(ad).Open());
                yazici.Write(icerik);
            }
        }

        return bellek.ToArray();
    }

    private static byte[] Degistir(byte[] dosya, string girdi, Func<string, string> degistir)
    {
        using var bellek = new MemoryStream();
        bellek.Write(dosya);
        using (var zip = new ZipArchive(bellek, ZipArchiveMode.Update, leaveOpen: true))
        {
            using var akis = zip.GetEntry(girdi)!.Open();
            var eski = new StreamReader(akis).ReadToEnd();
            var yeni = degistir(eski);
            yeni.Should().NotBe(eski, "denemenin anlamı dosyanın değişmesine bağlı");
            akis.SetLength(0);
            akis.Write(Encoding.UTF8.GetBytes(yeni));
        }

        return bellek.ToArray();
    }
}
