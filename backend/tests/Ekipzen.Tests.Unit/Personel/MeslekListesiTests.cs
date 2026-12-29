using Ekipzen.Application.Features.Personnel.Occupations;
using Ekipzen.Domain.Common;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Personel;

/// <summary>Meslek kodu araması. 99 ile başlayan kodlar ve meslekleri uydurmadır.</summary>
public sealed class MeslekListesiTests
{
    private static readonly OccupationList Liste = Oku(
        "# açıklama satırı",
        "9901.01\tIşık Şefi (Sahne)",
        "9901.02\tSahne Dekorcusu",
        "9902.05\tİç Mekân Çiçek Ustası",
        "9902.50\tÖn Muhasebe Görevlisi",
        "9903.02\tBaşçiçekçi");

    [Theory]
    [InlineData("ışık", "9901.01")]
    [InlineData("ISIK SEFI", "9901.01")]
    [InlineData("İŞIK", "9901.01")]
    [InlineData("  sahne   ışık ", "9901.01")]
    [InlineData("gorevli on", "9902.50")]
    [InlineData("mekan", "9902.05")]
    [InlineData("9902.05", "9902.05")]
    [InlineData("990205", "9902.05")]
    [InlineData("9901", "9901.01 9901.02")]
    [InlineData("çiçek", "9902.05 9903.02")]
    [InlineData("sahne muhasebe", "")]
    public void Arama_HarfeVeKelimeSirasinaTakilmaz(string aranan, string beklenen)
    {
        var bulunan = Liste.Search(aranan);

        string.Join(' ', bulunan.Items.Select(m => m.Code)).Should().Be(beklenen);
        bulunan.Total.Should().Be(bulunan.Items.Count);
    }

    [Fact]
    public void Arama_KelimeyleBaslayanOnceGelir()
    {
        var liste = Oku("9901.01\tBaşçiçekçi", "9901.02\tÇiçekçi");

        liste.Search("çiçek").Items.Should().Equal(new NamedCode("9901.02", "Çiçekçi"), new NamedCode("9901.01", "Başçiçekçi"));
    }

    [Fact]
    public void CokSonuc_Sinirlanir_KacTaneOldugunuSoyler()
    {
        var liste = Oku([.. Enumerable.Range(0, 80).Select(no => $"9900.{no:00}\tDeneme Ustası {no}")]);

        foreach (var aranan in new[] { null, "", "usta" })
        {
            var bulunan = liste.Search(aranan);
            bulunan.Items.Should().HaveCount(OccupationList.PageSize);
            bulunan.Items[0].Code.Should().Be("9900.00");
            bulunan.Total.Should().Be(80);
        }
    }

    [Theory]
    [InlineData("9901.1\tEksik haneli")]
    [InlineData("9901.01 Sekmesiz")]
    [InlineData("9901.01\t ")]
    public void BozukSatir_ListeyiDurdurur(string satir) =>
        ((Action)(() => Oku("9901.02\tDeneme", satir))).Should().Throw<FormatException>();

    [Fact]
    public void YinelenenKod_ListeyiDurdurur() =>
        ((Action)(() => Oku("9901.01\tBiri", "9901.01\tÖteki"))).Should().Throw<FormatException>();

    /// <summary>Yeni liste konurken bozulan satır ya da yarım kalan dosya yayına çıkmadan burada düşer.</summary>
    [Fact]
    public void DepodakiListe_TamOkunur()
    {
        var liste = OccupationList.ReadOfficial();

        liste.Search(null).Total.Should().BeGreaterThan(7000);
        liste.Search("yat kaptanı").Items.Should().Equal(new NamedCode("3152.18", "Yat Kaptanı"));
        liste.Search("4132.10").Items.Should().Equal(new NamedCode("4132.10", "Veri Giriş Elemanı"));
    }

    private static OccupationList Oku(params string[] satirlar) => OccupationList.Read(new StringReader(string.Join('\n', satirlar)));
}
