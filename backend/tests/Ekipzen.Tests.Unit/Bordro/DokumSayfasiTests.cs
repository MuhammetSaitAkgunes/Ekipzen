using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll.Payslips;
using FluentAssertions;
using FluentValidation;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>Müşavirin programından gelen Excel'in okunması.</summary>
public sealed class DokumSayfasiTests
{
    [Fact]
    public void SablondakiHerKalem_Taninir()
    {
        var basliklar = new[] { "Personel no", "Ad soyad" }.Concat(ExternalStatementSheet.LineHeaders).ToArray();
        var satir = new object[] { 5d, "Ayşe Yılmaz" }.Concat(Enumerable.Range(1, 17).Select(i => (object)(double)i)).ToArray();

        var okunan = ExternalStatementSheet.Read(Sayfa(basliklar, satir)).Rows.Single();

        okunan.Row.Should().BeEquivalentTo(new { EmployeeId = 5, FullName = "Ayşe Yılmaz", NationalId = (string?)null });
        okunan.Row.Amounts.OrderBy(a => a.Key).Select(a => (a.Key, a.Value)).Should().Equal(
            Enum.GetValues<StatementLine>().Select((kalem, i) => (kalem, i + 1m)), "şablonun sırası kalemlerin sırasıdır");
    }

    /// <summary>Başlık üstte olmayabilir; büyük küçük harf, noktalama ve parantez içi açıklama ayırt edilmez.</summary>
    [Fact]
    public void BaskaDosyaninBasliklari_Bulunur_TaninmayanSutunAtlanir()
    {
        var okunan = ExternalStatementSheet.Read(Sayfa(
            ["Kasım 2026 icmali"], ["T.C. KİMLİK NO", "SSK İŞÇİ", "Bilinmeyen", "NET ÖDENEN (TL)"], ["10000000146", "6.300,00", "x", 34_000.004d])).Rows.Single();

        (okunan.Number, okunan.Problem, okunan.Row.NationalId).Should().Be((3, null, "10000000146"));
        okunan.Row.Amounts.Should().Equal(new Dictionary<StatementLine, decimal>
        {
            [StatementLine.EmployeePremium] = 6_300m, [StatementLine.AmountPayable] = 34_000m,
        });
    }

    [Theory]
    [InlineData("12.345,67", "12345.67")]
    [InlineData("12345,6", "12345.6")]
    [InlineData("12345 TL", "12345")]
    [InlineData("0", "0")]
    [InlineData("1.234.567,00 ₺", "1234567")]
    [InlineData("12345.67", null)]
    [InlineData("12,345.67", null)]
    [InlineData("٣٤", null)]
    [InlineData("1٣,50", null)]
    [InlineData("-5", null)]
    [InlineData("1,234", null)]
    [InlineData("yok", null)]
    public void Tutar_TurkceYazimiylaOkunur_BelirsizOlanSorundur(string yazilan, string? beklenen)
    {
        var okunan = ExternalStatementSheet.Read(Sayfa(["TC", "Net"], ["10000000146", yazilan])).Rows.Single();

        (okunan.Problem is null).Should().Be(beklenen is not null);
        okunan.Row.Amounts.GetValueOrDefault(StatementLine.NetPay).Should().Be(
            beklenen is null ? 0m : decimal.Parse(beklenen, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Eksi ve sığmayan sayılar yazılmaz; bir tutarı okunamayan satırın ötekileri de yazılmaz.</summary>
    [Theory]
    [InlineData(-1d)]
    [InlineData(1e30)]
    [InlineData(double.NaN)]
    public void BozukSayi_SatirinSorunudur(double sayi) => ExternalStatementSheet
        .Read(Sayfa(["TC", "Net", "Brüt"], ["10000000146", sayi, 5d])).Rows.Single().Problem.Should().NotBeNull();

    [Fact]
    public void TaninanSutunuOlmayanDosya_Reddedilir()
    {
        FluentActions.Invoking(() => ExternalStatementSheet.Read(Sayfa(["TC", "Ad soyad"], ["10000000146", "Ayşe"]))).Should().Throw<ValidationException>();
        FluentActions.Invoking(() => ExternalStatementSheet.Read(Sayfa(["Personel no", "Net"], [5d, 1d]))).Should().Throw<ValidationException>();
    }

    /// <summary>Hangi sütunun doğru olduğu bilinemez; ilkini sessizce almak yanlış fark gösterirdi.</summary>
    [Theory]
    [InlineData("Brüt", "Toplam brüt (TL)", "\"Brüt\" ve \"Toplam brüt\"")]
    [InlineData("Net", "NET", "\"Net\" ve \"NET\"")]
    public void AyniKaleminIkiSutunu_AdlariylaReddedilir(string ilk, string ikinci, string beklenen) =>
        FluentActions.Invoking(() => ExternalStatementSheet.Read(Sayfa(["TC", ilk, ikinci], ["10000000146", 5d, 6d])))
            .Should().Throw<ValidationException>().Which.Errors.Single().ErrorMessage.Should().Contain(beklenen);

    /// <summary>Toplam satırı kişi değildir, sorun da sayılmaz. Kimliği yazılmamış öteki satır yine söylenir.</summary>
    [Theory]
    [InlineData("Toplamlar:", true)]
    [InlineData("GENEL TOPLAM", true)]
    [InlineData("Toplam (6 kişi)", true)]
    [InlineData("Toplama Bilgisayar", false)]
    [InlineData("", false)]
    public void ToplamSatiri_Atlanir(string ad, bool atlanir) =>
        ExternalStatementSheet.Read(Sayfa(["TC", "Adı Soyadı", "Net"], ["10000000146", "Ayşe Yılmaz", 5d], ["", ad, 5d]))
            .Rows.Count(satir => satir.Problem is not null).Should().Be(atlanir ? 0 : 1);

    /// <summary>TC'si yazılı kişi, adı ne olursa olsun kişidir.</summary>
    [Fact]
    public void AdiToplamOlanKisi_TcsiVarsaOkunur() =>
        ExternalStatementSheet.Read(Sayfa(["TC", "Ad soyad", "Net"], ["10000000146", "Toplam", 5d])).Rows.Should().ContainSingle();

    private static Sheet Sayfa(params object[][] satirlar) => new("Sayfa",
        [.. satirlar.Select((satir, i) => new SheetRow(i + 1, [.. satir.Select(h => h is double sayi ? SheetCell.Of(sayi) : SheetCell.Of((string)h))]))], false);
}
