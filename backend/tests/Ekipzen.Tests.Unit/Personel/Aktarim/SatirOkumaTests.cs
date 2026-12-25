using System.Globalization;
using Ekipzen.Application;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Personnel;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Unit.Personel.Aktarim;

/// <summary>
/// Kabul ölçütü: Excel'in bozduğu değer ya doğru okunur ya da açıkça hata verir, sessizce yanlış yazılmaz.
/// </summary>
public sealed class SatirOkumaTests
{
    private const string Tc = "11111111110";
    private const string Iban = "TR330006100519786457841326";

    private readonly IValidator<EmployeeCard> _kurallar = new ServiceCollection()
        .AddApplication().AddSingleton(TimeProvider.System).BuildServiceProvider().GetRequiredService<IValidator<EmployeeCard>>();

    [Fact]
    public void Tc_SayiyaDonmusOlsaDaEksiksizOkunur()
    {
        Kart(ImportField.NationalId, SheetCell.Of(11111111110d)).NationalId.Should().Be(Tc);
        Kart(ImportField.NationalId, SheetCell.Of("\u00a0111 111 111 10 ")).NationalId.Should().Be(Tc);

        Hata(ImportField.NationalId, SheetCell.Of(11111111110.5)).Should().Contain("geçersiz");
        Hata(ImportField.NationalId, SheetCell.Of("1,11111E+10")).Should().Contain("geçersiz");
        Hata(ImportField.NationalId, SheetCell.Of(1e300)).Should().Contain("son haneleri kaybolmuş");
        Hata(ImportField.Phone, SheetCell.Of(3.30006100519786e23)).Should().Contain("son haneleri kaybolmuş");
        Hata(ImportField.NationalId, SheetCell.Of(new DateTime(2026, 1, 5))).Should().Contain("tarihe çevirmiş");
    }

    [Fact]
    public void Iban_SayiyaDonmusseReddedilir_BosluklarVeEksikTrDuzelir()
    {
        Kart(ImportField.Iban, SheetCell.Of(" tr33 0006 1005 1978 6457 8413 26")).Iban.Should().Be(Iban);
        Kart(ImportField.Iban, SheetCell.Of("33 0006 1005 1978 6457 8413 26")).Iban.Should().Be(Iban);

        Hata(ImportField.Iban, SheetCell.Of(3.30006100519786e23)).Should().Contain("son haneleri kaybolmuş");
        Hata(ImportField.Iban, SheetCell.Of("330006100519786457841300")).Should().Contain("IBAN geçersiz");
        Hata(ImportField.Iban, SheetCell.Of("3,30006E+23")).Should().Contain("IBAN geçersiz");
    }

    [Theory]
    [InlineData(5550000000d, "05550000000")]
    [InlineData(905550000000d, "+905550000000")]
    [InlineData(4440000d, "4440000")]
    public void Telefon_SayiyaDonunceKaybolanBasiGeriGelir(double sayi, string beklenen) =>
        Kart(ImportField.Phone, SheetCell.Of(sayi)).Phone.Should().Be(beklenen);

    [Theory]
    [InlineData("05.01.2026")]
    [InlineData(" 5.1.2026 ")]
    [InlineData("05/01/2026")]
    [InlineData("05-01-2026")]
    [InlineData("2026-01-05")]
    [InlineData("5 Ocak 2026")]
    [InlineData("5 OCAK 2026")]
    [InlineData("05.01.2026 00:00:00")]
    public void Tarih_YayginYazimlariylaOkunur_GunOnceGelir(string yazim) =>
        Kart(ImportField.BirthDate, SheetCell.Of(yazim.Replace("2026", "1990", StringComparison.Ordinal)))
            .BirthDate.Should().Be(new DateOnly(1990, 1, 5));

    [Fact]
    public void Tarih_EminOlunamayanOkunmaz()
    {
        Kart(ImportField.BirthDate, SheetCell.Of(new DateTime(1990, 1, 5, 13, 0, 0))).BirthDate.Should().Be(new DateOnly(1990, 1, 5));

        Hata(ImportField.BirthDate, SheetCell.Of("05.01.90")).Should().Contain("dört haneli");
        Hata(ImportField.BirthDate, SheetCell.Of("01/13/1990")).Should().StartWith("Tarih okunamadı");
        Hata(ImportField.BirthDate, SheetCell.Of("31.02.1990")).Should().StartWith("Tarih okunamadı");
        Hata(ImportField.BirthDate, SheetCell.Of("1990")).Should().StartWith("Tarih okunamadı");
        Hata(ImportField.BirthDate, SheetCell.Of(32878)).Should().StartWith("Hücre tarih değil");
        Hata(ImportField.BirthDate, SheetCell.Of(new DateTime(1900, 1, 5))).Should().Be("Doğum tarihi geçersiz.");
    }

    [Fact]
    public void MeslekKodu_SondakiVeBastakiSifiriGeriGelir_NoktasizTamamlanmaz()
    {
        Kart(ImportField.OccupationCode, SheetCell.Of(2411.5)).OccupationCode.Should().Be("2411.50");
        Kart(ImportField.OccupationCode, SheetCell.Of(110.01)).OccupationCode.Should().Be("0110.01");
        Hata(ImportField.OccupationCode, SheetCell.Of(2411)).Should().Contain("2411.05 biçiminde");
        Hata(ImportField.OccupationCode, SheetCell.Of(2411.055)).Should().Contain("2411.05 biçiminde");
    }

    [Fact]
    public void Secenekler_YazimFarkiylaTaninir_TaninmayanSoylenir()
    {
        Kart(ImportField.EducationLevel, SheetCell.Of("LİSE MEZUNU")).EducationLevel.Should().Be(EducationLevel.HighSchool);
        Kart(ImportField.EducationLevel, SheetCell.Of("Önlisans")).EducationLevel.Should().Be(EducationLevel.University);
        Kart(ImportField.EducationLevel, SheetCell.Of("MYO")).EducationLevel.Should().Be(EducationLevel.University);
        Kart(ImportField.EducationLevel, SheetCell.Of("Açıköğretim Lisesi")).EducationLevel.Should().Be(EducationLevel.HighSchool);
        Kart(ImportField.ContractType, SheetCell.Of("belirsiz süreli")).ContractType.Should().Be(ContractType.Indefinite);
        Kart(ImportField.WorkType, SheetCell.Of("Part-time")).WorkType.Should().Be(WorkType.PartTime);

        Hata(ImportField.EducationLevel, SheetCell.Of("Lise terk")).Should().StartWith("Tanınmadı.");
        Hata(ImportField.WorkType, SheetCell.Of("Stajyer")).Should().Be("Tanınmadı. Şunlardan biri yazılmalı: Tam zamanlı, Kısmi zamanlı, Uzaktan.");
    }

    [Fact]
    public void BosYaDaCizgiliHucre_BosAlandir_HataliHucreDegildir()
    {
        Kart(ImportField.Phone, SheetCell.Of("-")).Phone.Should().BeNull();
        Kart(ImportField.TerminationDate, SheetCell.Of(" — ")).TerminationDate.Should().BeNull();
        Kart(ImportField.EducationLevel, default).EducationLevel.Should().BeNull();

        Hata(ImportField.JobTitle, SheetCell.Unusable).Should().StartWith("Hücre okunamadı");
        Hata(ImportField.HireDate, SheetCell.Unusable).Should().StartWith("Hücre tarih değil");
    }

    [Fact]
    public void AdSoyadTekSutunda_SonKelimeSoyaddir_HatasiOSutunaYazilir()
    {
        var okunan = AdSoyad("  Ayşe  Nur Yılmaz ");
        (okunan.Card.FirstName, okunan.Card.LastName).Should().Be(("Ayşe Nur", "Yılmaz"));

        AdSoyad("Ayşe").Issues.Should().ContainSingle().Which.Should().Be(new ImportIssue(ImportField.FullName, "'Soyad' boş olmamalı."));

        ParsedRow AdSoyad(string metin) => new EmployeeRowParser(
                new Dictionary<ImportField, int> { [ImportField.FullName] = 1, [ImportField.HireDate] = 0 }, _kurallar)
            .Parse(new SheetRow(2, [SheetCell.Of(new DateTime(2026, 1, 5)), SheetCell.Of(metin)]));
    }

    /// <summary>Kabul ölçütü: kurallar yalnız kartın kurallarıdır; formun reddettiğini dosya da reddeder.</summary>
    [Fact]
    public void KartinKurallari_AyniMetinleUygulanir()
    {
        var satir = Oku((ImportField.LastName, SheetCell.Of(" ")), (ImportField.Email, SheetCell.Of("ayse")));

        satir.Issues.Should().BeEquivalentTo(_kurallar.Validate(satir.Card).Errors
            .Select(h => new ImportIssue(Enum.Parse<ImportField>(h.PropertyName), h.ErrorMessage)));
        satir.Issues.Select(s => s.Field).Should().Equal(ImportField.LastName, ImportField.Email);
    }

    /// <summary>Sütunu kaymış dosya: numara şifresiz bir alana yazılmadan reddedilir.</summary>
    [Fact]
    public void YanlisSutunaDusenTcYaDaIban_Reddedilir()
    {
        Hata(ImportField.Phone, SheetCell.Of(11111111110d)).Should().Contain("Kendi alanına yazın");
        Hata(ImportField.Address, SheetCell.Of(Iban)).Should().Contain("Kendi alanına yazın");
    }

    [Fact]
    public void ButunKartAlanlari_DosyadanGelebilir() =>
        typeof(EmployeeCard).GetProperties().Select(alan => alan.Name)
            .Should().BeEquivalentTo(Enum.GetNames<ImportField>().Except([nameof(ImportField.FullName)]));

    [Fact]
    public void DosyadaTekrarEdenKisi_HicbirSatirdaSessizceSecilmez()
    {
        var hatalar = Isaretle(
            Satir(2, "Ayşe Yılmaz", Tc), Satir(3, "Ayşe Yılmaz", "22222222220"), Satir(4, "Başka Kişi", Tc),
            Satir(5, "Işık Kaya", null), Satir(6, "IŞIK KAYA", null), Satir(7, "Işık Kaya", "33333333330"),
            Satir(8, "Tek Kişi", null), Satir(9, null, null), Satir(10, null, null));

        hatalar[2].Should().Be("Aynı TC kimlik numarası 4. satırda da var.");
        hatalar[4].Should().Be("Aynı TC kimlik numarası 2. satırda da var.");
        hatalar[5].Should().StartWith("Aynı ad ve işe giriş tarihi 6, 7. satırda da var.");
        hatalar[6].Should().StartWith("Aynı ad ve işe giriş tarihi 5, 7. satırda da var.");
        hatalar.Keys.Should().BeEquivalentTo([2, 4, 5, 6], "numarası farklı olan adaşlar ayrı kişilerdir");

        static ParsedRow Satir(int no, string? ad, string? tc) => new(
            no, new EmployeeCard { FirstName = ad?.Split(' ')[0], LastName = ad?.Split(' ')[1], NationalId = tc, HireDate = new(2026, 1, 5) }, []);
        static Dictionary<int, string> Isaretle(params ParsedRow[] satirlar) =>
            RepeatedRows.Mark(satirlar).Where(s => s.Issues.Count > 0).ToDictionary(s => s.Number, s => s.Issues.Single().Message);
    }

    [Fact]
    public void GonderimNumarasi_AyniAktarimdaAyni_IcerikDegisinceBaskadir()
    {
        var istek = Guid.NewGuid();
        var secim = new ImportSelection([1, 2], "Personel", 1, new Dictionary<int, ImportField> { [0] = ImportField.FullName, [1] = ImportField.Iban });
        var ters = secim with { Columns = new Dictionary<int, ImportField> { [1] = ImportField.Iban, [0] = ImportField.FullName }, Content = [1, 2] };

        ters.RowIds(istek)(5).Should().Be(secim.RowIds(istek)(5));
        Guid[] baskalar =
        [
            secim.RowIds(istek)(6),
            secim.RowIds(Guid.NewGuid())(5),
            (secim with { Content = [1, 3] }).RowIds(istek)(5),
            (secim with { Sheet = "Başka" }).RowIds(istek)(5),
            (secim with { Columns = new Dictionary<int, ImportField> { [0] = ImportField.FullName } }).RowIds(istek)(5),
        ];
        baskalar.Append(secim.RowIds(istek)(5)).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void KisiselDegerTasiyanKayitlarinMetni_Bostur()
    {
        var satir = Oku((ImportField.NationalId, SheetCell.Of(Tc)));

        string.Create(CultureInfo.InvariantCulture, $"{satir} {new SheetRow(2, [SheetCell.Of(Tc)])} {SheetCell.Of(Tc)}")
            .Should().NotContain("1111").And.NotContain("Ayşe");
    }

    private EmployeeCard Kart(ImportField alan, SheetCell hucre)
    {
        var satir = Oku((alan, hucre));
        satir.Issues.Should().BeEmpty();
        return satir.Card;
    }

    private string Hata(ImportField alan, SheetCell hucre)
    {
        var sorun = Oku((alan, hucre)).Issues.Should().ContainSingle().Subject;
        sorun.Field.Should().Be(alan);
        return sorun.Message;
    }

    /// <summary>Zorunlu alanları dolu bir satır; verilenler onların yerine geçer ya da eklenir.</summary>
    private ParsedRow Oku(params (ImportField Alan, SheetCell Hucre)[] hucreler)
    {
        var satir = new Dictionary<ImportField, SheetCell>
        {
            [ImportField.FirstName] = SheetCell.Of("Ayşe"),
            [ImportField.LastName] = SheetCell.Of("Yılmaz"),
            [ImportField.HireDate] = SheetCell.Of(new DateTime(2026, 1, 5)),
        };
        foreach (var (alan, hucre) in hucreler)
        {
            satir[alan] = hucre;
        }

        var sutunlar = satir.Keys.Select((alan, sira) => (alan, sira)).ToDictionary(s => s.alan, s => s.sira);
        return new EmployeeRowParser(sutunlar, _kurallar).Parse(new SheetRow(2, [.. satir.Values]));
    }
}
