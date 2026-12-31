using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Personel.Aktarim;

/// <summary>Kabul ölçütü: ücret ya doğru okunur ya da nedeni söylenip hiç yazılmaz; kişinin eklenmesini durdurmaz.</summary>
public sealed class UcretOkumaTests
{
    private static readonly DateOnly Kasim = new(2026, 11, 1);

    private static readonly EmployeeCard Kisi = new() { FirstName = "Ayşe", LastName = "Yılmaz", HireDate = new(2025, 1, 6) };

    private static readonly decimal AsgariNet = StatutoryCalendar.Official.Find(Kasim)!.MinimumWage(WageBasis.Net);

    [Fact]
    public void AylikUcret_NetYaDaBrutOkunur()
    {
        Oku("45.000,50", "N", "Aylık").Should().Be(new ImportWage(Kasim, new WageTerms(45_000.50m, WageBasis.Net)));
        Oku(45_000d, "Brüt", "AY").Should().Be(new ImportWage(Kasim, new WageTerms(45_000m, WageBasis.Gross)));
        Oku(45_000d, "b", "Aylık", asgari: "Hayır").Terms!.Basis.Should().Be(WageBasis.Gross);
    }

    [Fact]
    public void AsgariUcretli_TutariYoksaOAyinAsgariUcretidir_TutmayanTutarYazilmaz()
    {
        Oku(null, "N", "Aylık", asgari: "Evet").Terms.Should().Be(new WageTerms(AsgariNet, WageBasis.Net));
        Oku(0d, "B", "Aylık", asgari: "E").Terms.Should().Be(new WageTerms(33_030m, WageBasis.Gross));
        Oku((double)AsgariNet, "N", "Aylık", asgari: "Evet").Notice.Should().BeNull();

        var tutmayan = Oku(22_104.67, "N", "Aylık", asgari: "Evet");
        (tutmayan.Terms, tutmayan.Notice).Should().Be(
            (null, "Asgari ücretli yazıyor ama tutar o ayın asgari ücretini tutmuyor. Hangisi doğruysa kartından yazın."));
    }

    [Theory]
    [InlineData(1500d, "N", "Günlük", null, "Ücret günlük.")]
    [InlineData(200d, "N", "Saatlik", null, "Ücret saatlik.")]
    [InlineData(45000d, "N", "Haftalık", null, "Ücret türü: Tanınmadı.")]
    [InlineData(45000d, "N", null, null, "Ücretin aylık mı, günlük mü")]
    [InlineData(45000d, null, "Aylık", null, "Ücretin net mi brüt mü")]
    [InlineData(45000d, "?", "Aylık", null, "Net/brüt: Tanınmadı.")]
    [InlineData(45000d, "N", "Aylık", "belki", "Asgari ücretli: Tanınmadı.")]
    [InlineData(null, "N", "Aylık", "Hayır", "Dosyada tutar yok.")]
    [InlineData(-5d, "N", "Aylık", null, "Tutar: Okunamadı.")]
    [InlineData(10000001d, "N", "Aylık", null, "Tutar on milyon")]
    public void EminOlunamayanUcret_NedeniyleBirlikteYazilmaz(double? tutar, string? tur, string? nevi, string? asgari, string neden)
    {
        var ucret = Oku(tutar, tur, nevi, asgari);

        ucret.Terms.Should().BeNull();
        ucret.Notice.Should().StartWith(neden);
    }

    [Fact]
    public void AsgariUcretinAltindaki_UyariylaYazilir_KismiSureliyeUyariYoktur()
    {
        Oku(20_000d, "N", "Aylık").Should().Be(new ImportWage(
            Kasim, new WageTerms(20_000m, WageBasis.Net), "Yazılır, ama o ayın asgari ücretinin altında. Kısmi süreli değilse bordrosu hesaplanmaz."));
        Oku(20_000d, "N", "Aylık", kisi: Kisi with { WorkType = WorkType.PartTime }).Notice.Should().BeNull();
    }

    /// <summary>"33.030", Excel'de 33,03 olur. Kısmi süreliye uyarı bile çıkmazdı.</summary>
    [Fact]
    public void AsgariUcretinOndaBirindenKucukTutar_Yazilmaz()
    {
        var kismi = Kisi with { WorkType = WorkType.PartTime };
        foreach (var bozuk in new object[] { 33.03, "45", 3_302.99 })
        {
            Oku(bozuk, "B", "Aylık", kisi: kismi).Should().Match<ImportWage>(u => u.Terms == null && u.Notice!.StartsWith("Tutar o ayın asgari ücretinin onda birinden küçük"));
        }

        Oku(3_303d, "B", "Aylık", kisi: kismi).Terms.Should().NotBeNull();
    }

    [Fact]
    public void AsgariUcretli_ExcelinDogruYanlisDegerindenOkunur()
    {
        Oku(null, "B", "Aylık", asgari: true).Terms.Should().Be(new WageTerms(33_030m, WageBasis.Gross));
        Oku(null, "B", "Aylık", asgari: "DOĞRU").Terms.Should().Be(new WageTerms(33_030m, WageBasis.Gross));
        Oku(45_000d, "B", "Aylık", asgari: false).Should().Be(new ImportWage(Kasim, new WageTerms(45_000m, WageBasis.Gross)));
        Oku(null, "B", "Aylık", asgari: false).Notice.Should().Be("Dosyada tutar yok.");
    }

    [Fact]
    public void AydanOnceAyrilanaVeAySecilmeyene_UcretYazilmaz()
    {
        Oku(45_000d, "N", "Aylık", kisi: Kisi with { TerminationDate = new(2026, 10, 31) }).Notice.Should().Be("Kişi bu aydan önce ayrılmış.");
        Oku(45_000d, "N", "Aylık", kisi: Kisi with { TerminationDate = new(2026, 11, 1) }).Terms.Should().NotBeNull();
        Oku(45_000d, "N", "Aylık", ay: null).Should().BeNull("kaydetmek zaten ay ister; önizleme bunu her satırda yinelemez");
    }

    [Fact]
    public void UcretSutunuYoksaUcretOkunmaz_NeviSutunuYoksaAylikSayilir()
    {
        new WageReader(new Dictionary<ImportField, int> { [ImportField.WageBasis] = 0 }, Kasim, StatutoryCalendar.Official)
            .Read(new SheetRow(2, [SheetCell.Of("N")]), Kisi).Should().BeNull();
        new WageReader(
                new Dictionary<ImportField, int> { [ImportField.WageBasis] = 0, [ImportField.Wage] = 1 }, Kasim, StatutoryCalendar.Official)
            .Read(new SheetRow(2, [SheetCell.Of("N"), SheetCell.Of(45_000)]), Kisi)!.Terms.Should().Be(new WageTerms(45_000m, WageBasis.Net));
    }

    /// <summary>Hiçbir metin tutarı yinelemez; ücret günlüğe ve hata yazısına düşmez.</summary>
    [Fact]
    public void KayitlarinMetninde_TutarYoktur() =>
        $"{Oku(45_678d, "N", "Aylık")} {new WrittenWage(Kasim, new WageTerms(45_678m, WageBasis.Net))}".Should().NotContain("45");

    private static ImportWage Oku(object? tutar, string? tur, string? nevi, object? asgari = null, EmployeeCard? kisi = null) =>
        Oku(tutar, tur, nevi, asgari, kisi, Kasim);

    private static ImportWage? Oku(object? tutar, string? tur, string? nevi, DateOnly? ay) => Oku(tutar, tur, nevi, null, null, ay);

    private static ImportWage Oku(object? tutar, string? tur, string? nevi, object? asgari, EmployeeCard? kisi, DateOnly? ay)
    {
        ImportField[] alanlar = [ImportField.Wage, ImportField.WageBasis, ImportField.WageKind, ImportField.IsMinimumWage];
        return new WageReader(alanlar.Index().ToDictionary(a => a.Item, a => a.Index), ay, StatutoryCalendar.Official)
            .Read(new SheetRow(2, [Hucre(tutar), Hucre(tur), Hucre(nevi), Hucre(asgari)]), kisi ?? Kisi)!;
    }

    private static SheetCell Hucre(object? deger) => deger switch
    {
        null => default,
        double sayi => SheetCell.Of(sayi),
        bool dogru => SheetCell.Of(dogru),
        var metin => SheetCell.Of((string)metin),
    };
}
