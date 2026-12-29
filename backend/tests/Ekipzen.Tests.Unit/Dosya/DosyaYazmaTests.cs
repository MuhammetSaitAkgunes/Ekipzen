using ClosedXML.Excel;
using Ekipzen.Infrastructure.Spreadsheets;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Dosya;

/// <summary>İki Excel yazıcısı. Yazılan her şey başka bir kitaplıkla okununca aynısı çıkmalı.</summary>
public sealed class DosyaYazmaTests
{
    private static readonly OutputSheet Sayfa = new("Deneme",
    [
        [OutputCell.Header("Başlık"), OutputCell.RequiredHeader("Zorunlu")],
        [
            OutputCell.Of("Şükrü Çağrı Iğdır İĞÜŞÖÇ"), OutputCell.Of(12.5m), OutputCell.Amount(35_300.45m),
            OutputCell.Of(new DateOnly(2026, 12, 31)), OutputCell.Of((string?)null), OutputCell.Of("0012"),
        ],
        [],
        [OutputCell.Of("son")],
    ])
    {
        ColumnWidths = [20, 10],
        Merged = [new(0, 0, 1)],
        FrozenRows = 1,
    };

    public static TheoryData<string> Bicimler => ["xls", "xlsx"];

    [Theory]
    [MemberData(nameof(Bicimler))]
    public void MetinSayiVeTarih_AynenGeriOkunur(string bicim)
    {
        var okunan = OkunanSayfa.Oku(Yaz(bicim, Sayfa)).Should().ContainSingle().Which;

        okunan.Ad.Should().Be("Deneme");
        okunan.Satirlar[0][..2].Should().Equal("Başlık", "Zorunlu");
        okunan.Satirlar[1].Should().Equal("Şükrü Çağrı Iğdır İĞÜŞÖÇ", 12.5, 35_300.45, new DateTime(2026, 12, 31), null, "0012");
        okunan[3, 0].Should().Be("son");
    }

    /// <summary>Kabul ölçütü: "=" ile başlayan bir ad, dosyayı açan kişinin bilgisayarında formül olarak çalışmaz.</summary>
    [Theory]
    [MemberData(nameof(Bicimler))]
    public void FormuleBenzeyenMetin_MetinKalir(string bicim)
    {
        string[] metinler = ["=1+1", "+90 555", "-5", "@SUM(A1)", "=HYPERLINK(\"http://ornek.test\")", "\t=1", "<b>&amp;"];
        var dosya = Yaz(bicim, new OutputSheet("Sayfa", [.. metinler.Select(metin => new[] { OutputCell.Of(metin) })]));

        OkunanSayfa.Oku(dosya)[0].Satirlar.Select(satir => satir[0]).Should().Equal(metinler);
        if (bicim == "xlsx")
        {
            using var kitap = new XLWorkbook(new MemoryStream(dosya));
            kitap.Worksheet(1).CellsUsed().Should().OnlyContain(hucre => !hucre.HasFormula && hucre.DataType == XLDataType.Text);
        }
        else
        {
            KayitTurleri(dosya).Should().NotContain(0x0006, "0x0006 formül kaydıdır").And.Contain(0x00FD);
        }
    }

    /// <summary>Metin tablosu birçok kayda, dosya birçok yerleşim kesimine bölünür.</summary>
    [Theory]
    [MemberData(nameof(Bicimler))]
    public void BuyukDosya_EksiksizOkunur(string bicim)
    {
        const int satir = 3000;
        var sayfa = new OutputSheet("Büyük", [.. Enumerable.Range(0, satir).Select(i => new[]
        {
            OutputCell.Of($"{i} {new string('ş', i % 500)}"), OutputCell.Of(i), OutputCell.Of("aynı metin"),
        })]);

        var okunan = OkunanSayfa.Oku(Yaz(bicim, sayfa))[0];

        okunan.Satirlar.Should().HaveCount(satir);
        okunan.Satirlar.Select((s, i) => ((string)s[0]! == $"{i} {new string('ş', i % 500)}") && s[1]!.Equals((double)i) && s[2]!.Equals("aynı metin"))
            .Should().NotContain(false);
    }

    [Fact]
    public void Xls_SigmayanMetniKesmez_Reddeder() =>
        FluentActions.Invoking(() => XlsWriter.Write(new OutputSheet("S", [[OutputCell.Of(new string('a', 4001))]])))
            .Should().Throw<InvalidOperationException>();

    [Fact]
    public void Hucre_MetneCevrilinceDegerYazmaz() =>
        (OutputCell.Of("11111111110").ToString() + OutputCell.Amount(45_000m) + Sayfa).Should().Be("OutputCellOutputCellOutputSheet Deneme");

    private static byte[] Yaz(string bicim, OutputSheet sayfa) => bicim == "xls" ? XlsWriter.Write(sayfa) : XlsxWriter.Write(sayfa);

    /// <summary>Kitap akışındaki kayıtların türleri; akış dosyanın ilk kesiminden başlar.</summary>
    private static HashSet<int> KayitTurleri(byte[] xls)
    {
        var turler = new HashSet<int>();
        for (var yer = 512; BitConverter.ToUInt16(xls, yer) != 0; yer += 4 + BitConverter.ToUInt16(xls, yer + 2))
        {
            turler.Add(BitConverter.ToUInt16(xls, yer));
        }

        return turler;
    }
}
