using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Infrastructure.PayrollFiles.Luca;
using FluentAssertions;
using FluentValidation;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>Bir programın dökümü Excel'de hiç düzeltilmeden okunur. Kişiler ve tutarlar uydurmadır.</summary>
public sealed class ProgramDokumuTests
{
    private const string SayfaAdi = "2026-KASIM  AYI MAAŞ BORDROSU";

    private static readonly DateOnly Kasim = new(2026, 11, 1);

    private static readonly object[] Basliklar =
    [
        "#", "Adı Soyadı", "TCKN", "Eksik Gün ", "Giriş T", "Çıkış T", "Kanun", "Ücret G/S", "T.Gün", "İz.Gün", "Nor.Kazanç", "Top.Kazanç",
        "Diğ.Kazanç", "SSK M.", "SSK İşveren", "SSK İşçi", "AGİ", "G.V.M", "Top.GVM", "Gel.Ver.", "Kalan GV", "Damga V", "Öz.Kesinti",
        "N.Ödenen", "Net Kazanç", "Normal Gün", " ", "Hafta Tatili", " ", "Yemek", " ", "İmza",
    ];

    private static readonly object[] Kisi =
    [
        1d, "DENEME BİR", "10000000146", " ", "2025-05-01", " ", "05510", "1.760,06G", 30d, 0d, 45_601.86, 52_801.86, 7_200d, 45_601.86, 9_918.40,
        6_384.26, 0d, 38_761.58, 417_556.34, 3_366.16, 3_366.16, 95.42, 0d, 42_500d, 42_600d, 25d, 36_002.85, 5d, 9_599.01, 24d, 7_200d,
    ];

    private static readonly object[] Toplamlar = Kisi.Select((h, i) => i switch { 1 => "Toplamlar:", _ => h is string ? " " : h }).ToArray();

    [Fact]
    public void Dokum_KalemKalemOkunur_DosyadaOlmayanKalemYazilmaz()
    {
        var okunan = Oku(Dokum(Kisi, Toplamlar), Toplam()).Single();

        (okunan.Number, okunan.Problem, okunan.Remark, okunan.Row.FullName, okunan.Row.NationalId).Should()
            .Be((13, null, null, "DENEME BİR", "10000000146"));
        okunan.Row.Amounts.Should().BeEquivalentTo(new Dictionary<StatementLine, decimal>
        {
            [StatementLine.GrossPay] = 52_801.86m, [StatementLine.PremiumBase] = 45_601.86m, [StatementLine.EmployeePremium] = 6_384.26m,
            [StatementLine.EmployerPremiumAndUnemployment] = 9_918.40m, [StatementLine.TaxBase] = 38_761.58m,
            [StatementLine.CumulativeTaxBase] = 417_556.34m, [StatementLine.IncomeTax] = 3_366.16m, [StatementLine.StampTax] = 95.42m,
            [StatementLine.NetPay] = 42_600m, [StatementLine.AmountPayable] = 42_500m,
        });
    }

    /// <summary>"SSK İşveren" bu dökümde iki payın toplamıdır; başlıkları genel olan dosyada yalnız sigorta payıdır.</summary>
    [Fact]
    public void AyniBaslik_ProgramaGoreAyriKalemdir()
    {
        var genel = Oku(new Sheet("Sayfa1", [Satir(1, "TC", "SSK İşveren"), Satir(2, "10000000146", 5d)], false)).Single();

        genel.Row.Amounts.Should().Equal(new Dictionary<StatementLine, decimal> { [StatementLine.EmployerPremium] = 5m });
    }

    /// <summary>Sondaki kazanç sütunları aydan aya değişir; genel listede tanınan bir ad taşısalar da okunmazlar.</summary>
    [Fact]
    public void SondakiSutunlarDegisince_SonucDegismez()
    {
        var kasim = Dokum(Kisi);
        SheetRow[] satirlar =
        [
            .. kasim.Rows.Select(satir => new SheetRow(satir.Number,
            [
                .. satir.Cells.Take(25),
                .. satir.Number switch
                {
                    12 => new[] { SheetCell.Of("Avans"), SheetCell.Of("Brüt"), SheetCell.Of("Fazla Mesai"), SheetCell.Of(" "), SheetCell.Of("İmza") },
                    13 => [SheetCell.Of(1d), SheetCell.Of(2d), SheetCell.Of("yok"), SheetCell.Of(-4d)],
                    _ => [],
                },
            ])),
        ];

        Oku(kasim with { Rows = satirlar }).Single().Should().BeEquivalentTo(Oku(kasim).Single());
    }

    [Theory]
    [InlineData(0d, false)]
    [InlineData(500d, true)]
    public void OzelKesinti_KalemeYazilmaz_DoluysaSoylenir(double kesinti, bool soylenir)
    {
        var okunan = Oku(Dokum([.. Kisi.Select((h, i) => i == 22 ? kesinti : h)])).Single();

        (okunan.Problem is null, okunan.Remark is not null).Should().Be((true, soylenir));
        okunan.Row.Amounts.Should().NotContainKeys(StatementLine.OtherDeductions, StatementLine.Garnishments);
    }

    /// <summary>Ay, etiketinin yanında yazar; başka ayın dosyası reddedilir.</summary>
    [Fact]
    public void BaskaAyinDosyasi_IkiAyiDaSoyleyerekReddedilir() =>
        FluentActions.Invoking(() => Oku(Dokum(Kisi), new DateOnly(2026, 12, 1))).Should().Throw<ValidationException>()
            .Which.Errors.Single().ErrorMessage.Should().Contain("Kasım 2026").And.Contain("Aralık 2026");

    /// <summary>
    /// Etiketli ay yoksa metinde adıyla geçen aya ve sayfa adına bakılır. Günü yazılmış tarih basım tarihi olabilir, ay sayılmaz;
    /// ay hiç yazmıyorsa dosya okunur.
    /// </summary>
    [Theory]
    [InlineData("Ay / Yıl", "KASIM / 2026", "Sayfa1", true)]
    [InlineData("Ay / Yıl", "EKİM / 2026", "Kasım 2026", false)]
    [InlineData("Dönem", "11/2026", "Sayfa1", true)]
    [InlineData("Dönem", "2026-10", "Sayfa1", false)]
    [InlineData("Dönem:", "01.11.2026 - 30.11.2026", "Sayfa1", true)]
    [InlineData("Dönem", "01.10.2026 - 31.10.2026", "Sayfa1", false)]
    [InlineData("Ekim 2026 icmali", "", "Sayfa1", false)]
    [InlineData("Ocak 2026 - Kasım 2026", "", "Sayfa1", true)]
    [InlineData("Basım: 5 Aralık 2026", "Sayfa 11 / 2026", "Sayfa1", true)]
    [InlineData("Örnek Ltd.", "", "2026-EKİM AYI", false)]
    [InlineData("Örnek Ltd.", "", "2026 AGUSTOS", false)]
    [InlineData("Örnek Ltd.", "", "Sayfa1", true)]
    public void Ay_YaziyorsaEkrandakiyleKarsilastirilir(string ilk, string ikinci, string sayfa, bool okunur)
    {
        var dosya = new Sheet(sayfa, [Satir(1, ilk, " ", ikinci), Satir(2, "TC", "Net"), Satir(3, "10000000146", 5d)], false);
        var oku = FluentActions.Invoking(() => Oku(dosya));

        if (okunur)
        {
            oku().Should().ContainSingle();
        }
        else
        {
            oku.Should().Throw<ValidationException>();
        }
    }

    /// <summary>Toplamların olduğu sayfa nerede dursa da okunan, kişilerin olduğu sayfadır.</summary>
    [Fact]
    public void ToplamSayfasi_OndeDursaDaKarismaz() => Oku(Toplam(), Dokum(Kisi)).Should().ContainSingle();

    [Fact]
    public void AyniBasliklarlaYalnizToplamTasiyanSayfa_KisiSayfasiSayilmaz() =>
        Oku(Dokum(Kisi), Dokum(Toplamlar) with { Name = "Toplam" }).Should().ContainSingle();

    [Fact]
    public void IkiSayfadaKisiVarsa_HangisininOkunacagiBilinmez() =>
        FluentActions.Invoking(() => Oku(Dokum(Kisi), Dokum(Kisi) with { Name = "Şube" })).Should().Throw<ValidationException>();

    [Fact]
    public void KisisiOlmayanDokum_Reddedilir() =>
        FluentActions.Invoking(() => Oku(Dokum(Toplamlar))).Should().Throw<ValidationException>();

    private static IReadOnlyList<ParsedExternalRow> Oku(params Sheet[] sayfalar) => Oku(sayfalar, Kasim);

    private static IReadOnlyList<ParsedExternalRow> Oku(Sheet sayfa, DateOnly ay) => Oku([sayfa], ay);

    private static IReadOnlyList<ParsedExternalRow> Oku(Sheet[] sayfalar, DateOnly ay) =>
        new ExternalStatementFile(new Hazir(sayfalar), [new LucaStatementFormat()]).Read([1], ay, CancellationToken.None).Rows;

    /// <summary>Üstünde firma bilgisi ve ay, 12. satırda başlık.</summary>
    private static Sheet Dokum(params object[][] satirlar) => new(SayfaAdi,
    [
        Satir(1, "MAAŞ BORDROSU"), Satir(3, "Kurum", " ", "Örnek Ltd. Şti."), Satir(5, "Adres", " ", "Deneme Mah. 29 Ekim Cad. No: 2026"),
        Satir(9, " ", "Ay / Yıl", " ", ":", "KASIM / 2026"), Satir(12, Basliklar), .. satirlar.Select((satir, i) => Satir(13 + i, satir)),
    ], false);

    private static Sheet Toplam() => new("KAZANÇ KESİNTİ TOPLAMLARI",
        [Satir(1, "Kazançlar", "Tutar"), Satir(2, "Normal Gün", 36_002.85), Satir(3, "Net", 42_500d), Satir(4, "Toplam", 52_801.86)], false);

    private static SheetRow Satir(int no, params object[] hucreler) =>
        new(no, [.. hucreler.Select(h => h is double sayi ? SheetCell.Of(sayi) : SheetCell.Of((string)h))]);

    private sealed class Hazir(IReadOnlyList<Sheet> sayfalar) : ISpreadsheetReader
    {
        public IReadOnlyList<Sheet> Read(byte[] content, int maxRows, string? sheet, CancellationToken cancellationToken) => sayfalar;
    }
}
