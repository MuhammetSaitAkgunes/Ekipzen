using System.Globalization;
using Ekipzen.Application;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Application.Features.Personnel.Occupations;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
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

    private static readonly OccupationList Meslekler = OccupationList.ReadOfficial();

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

        BosKalan(ImportField.Iban, SheetCell.Of(3.30006100519786e23)).Should().Contain("son haneleri kaybolmuş");
        BosKalan(ImportField.Iban, SheetCell.Of("330006100519786457841300")).Should().Contain("IBAN geçersiz");
        BosKalan(ImportField.Iban, SheetCell.Of("3,30006E+23")).Should().Contain("IBAN geçersiz");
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

    /// <summary>Kabul ölçütü: kod yalnız ya da adıyla, önde ya da arkada; noktası düşmüş ya da Excel'in bozduğu da okunur.</summary>
    [Theory]
    [InlineData("2411.05")]
    [InlineData("241105")]
    [InlineData("2411,05")]
    [InlineData("2411.05 Mali Denetçi")]
    [InlineData("2411.05-MALİ DENETÇİ")]
    [InlineData("2411.05 / Mali Denetçi")]
    [InlineData("2411.05 (mali denetçi)")]
    [InlineData("[2411.05] Mali Denetçi")]
    [InlineData("Mali Denetçi - 2411.05")]
    [InlineData("Mali Denetçi (241105)")]
    [InlineData("Mali Denetçi/2411.05")]
    [InlineData("241105 Mali")]
    public void MeslekKodu_YayginYazimlariylaOkunur(string yazilan)
    {
        var satir = Oku((ImportField.OccupationCode, SheetCell.Of(yazilan)));

        (satir.Card.OccupationCode, satir.Occupation).Should().Be(("2411.05", new("2411.05", "Mali Denetçi")));
        satir.Notices.Should().BeEmpty();
    }

    [Fact]
    public void MeslekKodu_ExcelinCevirdigiSayiVeTarihtenOkunur()
    {
        MeslekOku(SheetCell.Of(2411.05)).Kod.Should().Be("2411.05");
        MeslekOku(SheetCell.Of(241105)).Kod.Should().Be("2411.05");
        MeslekOku(SheetCell.Of(110.2)).Kod.Should().Be("0110.20");
        MeslekOku(SheetCell.Of(11001)).Kod.Should().Be("0110.01");
        MeslekOku(SheetCell.Of(new DateTime(2411, 5, 1))).Kod.Should().Be("2411.05");
        MeslekOku(SheetCell.Of("-")).Should().Be((null, null));
        MeslekOku(default).Should().Be((null, null));
    }

    /// <summary>Kabul ölçütü: okunamayan ya da listede olmayan kod yalnız o alanı boş bırakır, kişi yine kaydedilir.</summary>
    [Fact]
    public void MeslekKodu_OkunamayanBosKalir_SatirKaydedilir()
    {
        SheetCell[] okunamayan =
        [
            SheetCell.Of(2411), SheetCell.Of(2411.055), SheetCell.Of("Mali Denetçi"), SheetCell.Of("2411.05 2411.06"),
            SheetCell.Of(new DateTime(2411, 5, 2)), SheetCell.Unusable, SheetCell.Of($"2411.05 {Tc}"),
        ];
        foreach (var hucre in okunamayan)
        {
            MeslekOku(hucre).Uyari.Should().StartWith("Meslek kodu okunamadı, boş bırakıldı.").And.NotContain(Tc);
        }

        MeslekOku(SheetCell.Of("9999.99 Uydurma")).Should().Be((null, "Bu meslek kodu SGK listesinde yok, boş bırakıldı. Kartından, listede arayıp seçin."));
    }

    [Fact]
    public void MeslekAdi_KodlaUyusmuyorsa_KodYazilir_FarkSoylenir() =>
        MeslekOku(SheetCell.Of("2411.05 - Satış elemanı")).Should().Be((
            "2411.05",
            "Meslek adı kodla uyuşmuyor: dosyada \"Satış elemanı\", SGK listesinde \"Mali Denetçi\". Koda göre yazılır."));

    /// <summary>Hesap no sütununda IBAN da yazabilir; ikisi kendi alanına gider.</summary>
    [Fact]
    public void HesapNo_IbansaIbana_DegilseHesapNumarasinaYazilir()
    {
        Banka(SheetCell.Of("TR33 0006 1005 1978 6457 8413 26")).Should().Be((Iban, null));
        Banka(SheetCell.Of("330006100519786457841326")).Should().Be((Iban, null));
        Banka(SheetCell.Of(12345678d)).Should().Be((null, "12345678"));
        Banka(SheetCell.Of("0012-345678/9")).Should().Be((null, "0012-345678/9"));
        Banka(SheetCell.Of(0d)).Should().Be((null, null));

        BosKalan(ImportField.BankAccountNumber, SheetCell.Of(3.30006100519786e23)).Should().Contain("son haneleri kaybolmuş");
        Oku((ImportField.BankAccountNumber, SheetCell.Of("TR33 0006 1005 1978 6457 8413 27"))).Notices.Should().ContainSingle().Which.Should().Be(
            new ImportIssue(ImportField.Iban, "IBAN geçersiz. TR ile başlayan 26 karakteri kontrol edin. Banka bilgilerinin hepsi boş bırakıldı."));
        Oku((ImportField.Iban, SheetCell.Of("TR320010009999901234567890")), (ImportField.BankAccountNumber, SheetCell.Of(Iban)))
            .Notices.Should().Contain(s => s.Field == ImportField.BankAccountNumber && s.Message.StartsWith("IBAN sütununda başka bir IBAN var"));

        (string?, string?) Banka(SheetCell hucre)
        {
            var satir = Oku((ImportField.BankAccountNumber, hucre));
            satir.Issues.Concat(satir.Notices).Should().BeEmpty();
            return (satir.Card.Iban, satir.Card.BankAccountNumber);
        }
    }

    /// <summary>Kabul ölçütü: banka ya da sicil hücresindeki kusur kişiyi durdurmaz; TC'deki durdurur, kimliği o belirler.</summary>
    [Fact]
    public void BozukBankaYaDaSicilHucresi_YalnizKendiBilgisiniBosBirakir()
    {
        var satir = Oku(
            (ImportField.NationalId, SheetCell.Of(Tc)), (ImportField.BankName, SheetCell.Of("Örnek Banka")), (ImportField.BankBranch, SheetCell.Of("0123")),
            (ImportField.BankAccountNumber, SheetCell.Of("TR12")), (ImportField.InsuranceNumber, SheetCell.Of("YOK")));

        satir.Issues.Should().BeEmpty();
        satir.Card.Should().Be(new EmployeeCard { FirstName = "Ayşe", LastName = "Yılmaz", HireDate = new(2026, 1, 5), NationalId = Tc });
        satir.Notices.Select(u => u.Field).Should().BeEquivalentTo([ImportField.Iban, ImportField.InsuranceNumber]);
        satir.Notices.Should().AllSatisfy(u => u.Message.Should().EndWithEquivalentOf("boş bırakıldı.").And.NotContain("TR12"));

        var tc = Oku((ImportField.NationalId, SheetCell.Of("12345678901")), (ImportField.BankAccountNumber, SheetCell.Of("TR12")));
        tc.Issues.Should().ContainSingle().Which.Field.Should().Be(ImportField.NationalId);
    }

    [Fact]
    public void SicilNoVeSubeKodu_SayidanDaOkunur_SifirBosSayilir()
    {
        Kart(ImportField.InsuranceNumber, SheetCell.Of(11111111110d)).InsuranceNumber.Should().Be(Tc, "sicil no çoğu listede TC'dir");
        Kart(ImportField.InsuranceNumber, SheetCell.Of("0")).InsuranceNumber.Should().BeNull();
        Kart(ImportField.BankBranch, SheetCell.Of(123d)).BankBranch.Should().Be("123");
        BosKalan(ImportField.BankName, SheetCell.Of($"Örnek Banka {Iban}")).Should().Contain("Kendi alanına yazın");
    }

    /// <summary>Kabul ölçütü: önizlemede seçilen değer dosyada yazmayana uygulanır, dosyanın yazdığını değiştirmez.</summary>
    [Fact]
    public void TopluSecim_YalnizDosyadaYazmayanaUygulanir()
    {
        var secim = new ImportChoices
        {
            WorkType = WorkType.FullTime, Status = Bos with { Insurance = InsuranceStatus.FullCoverage, Disability = DisabilityDegree.None },
        };

        var bos = Oku(secim);
        var yazan = Oku(secim, (ImportField.WorkType, SheetCell.Of("Uzaktan")), (ImportField.Insurance, SheetCell.Of("Emekli")));

        (bos.Card.WorkType, bos.Status).Should().Be((WorkType.FullTime, secim.Status));
        (yazan.Card.WorkType, yazan.Status).Should().Be(
            (WorkType.Remote, Bos with { Insurance = InsuranceStatus.SupportPremium }), "olağan sigortalı için seçilenler emekliye uymaz");
        Oku().Status.Should().BeNull("seçilmeyen hiçbir şey varsayılmaz");
    }

    /// <summary>Resmî kod baştaki sıfırını yitirse de tanınır; yalnız açıklaması yazılan neden tahmin edilmez.</summary>
    [Theory]
    [InlineData("3", "03")]
    [InlineData("03", "03")]
    [InlineData("03 - İstifa", "03")]
    [InlineData("03-Belirsiz süreli iş sözleşmesinin işçi tarafından feshi (İSTİFA)", "03")]
    [InlineData("08 emeklilik", "08")]
    [InlineData("15 toplu işçi çıkarma", "15")]
    [InlineData("25-II", null)]
    [InlineData("25 II-e", null)]
    [InlineData("25-II-g devamsızlık", null)]
    [InlineData("25/II-e", null)]
    [InlineData("25-I", null)]
    [InlineData("25 işveren feshi", null)]
    [InlineData("25 ahlak ve iyi niyet", null)]
    [InlineData("17. madde", null)]
    [InlineData("17-ihbar", null)]
    [InlineData("14. madde kıdem", null)]
    [InlineData("15 yıl 3600 gün", null)]
    [InlineData("03 04", null)]
    [InlineData("04 istifa", null)]
    [InlineData("Kod: 3", null)]
    [InlineData("İstifa", null)]
    [InlineData("6", null)]
    [InlineData("3,5", null)]
    [InlineData("003", null)]
    [InlineData("-3", null)]
    public void AyrilisNedeni_KodundanOkunur(string yazilan, string? beklenen)
    {
        var satir = Oku((ImportField.TerminationDate, SheetCell.Of("30.11.2026")), (ImportField.TerminationReason, SheetCell.Of(yazilan)));

        satir.Card.TerminationReason.Should().Be(beklenen);
        satir.Issues.Select(s => (s.Field, s.Message)).Should().Equal(beklenen is null
            ? [(ImportField.TerminationReason, "Tanınmadı. Yalnız SGK'nın ayrılış nedeni kodu yazılmalı, ör. 03.")]
            : Array.Empty<(ImportField, string)>());
    }

    [Fact]
    public void AyrilisNedeni_SayiHucresindenDeOkunur_TarihsizYazilamaz()
    {
        Oku((ImportField.TerminationDate, SheetCell.Of("30.11.2026")), (ImportField.TerminationReason, SheetCell.Of(4d)))
            .Card.TerminationReason.Should().Be("04");
        Hata(ImportField.TerminationReason, SheetCell.Of(3d)).Should().Contain("ayrılış tarihiyle birlikte");
    }

    [Fact]
    public void SigortaVeVergiDurumu_YazimFarkiylaOkunur()
    {
        Durum(ImportField.Insurance, SheetCell.Of("SGDP")).Should().Be(Bos with { Insurance = InsuranceStatus.SupportPremium });
        Durum(ImportField.Incentive, SheetCell.Of(5510d)).Should().Be(Bos with { Incentive = "05510" });
        Durum(ImportField.Incentive, SheetCell.Of("05510 sayılı Kanun")).Should().Be(Bos with { Incentive = "05510" });
        Durum(ImportField.Incentive, SheetCell.Of("YOK")).Should().Be(Bos with { Incentive = InsuranceIncentives.None });
        Durum(ImportField.Disability, SheetCell.Of(2d)).Should().Be(Bos with { Disability = DisabilityDegree.Second });
        Durum(ImportField.Disability, SheetCell.Of("Yok")).Should().Be(Bos with { Disability = DisabilityDegree.None });
        Durum(ImportField.AppliesMinimumWageExemption, SheetCell.Of("hayır")).Should().Be(Bos with { AppliesMinimumWageExemption = false });
        Durum(ImportField.Incentive, SheetCell.Of("-")).Should().BeNull("hiçbir şey yazılmamış satır durum kaydı açmaz");

        foreach (var belirsiz in new[] { "99999", "Engelli", "5510 - 6111", "5510+14857", "5510, 6111", "4857 30" })
        {
            Hata(ImportField.Incentive, SheetCell.Of(belirsiz)).Should().Contain("Tek bir teşvik kanun numarası");
        }

        Hata(ImportField.Disability, SheetCell.Of("%60")).Should().StartWith("Tanınmadı.");
        Hata(ImportField.Insurance, SheetCell.Of("Bilmiyorum")).Should().StartWith("Tanınmadı.");
    }

    [Fact]
    public void Secenekler_YazimFarkiylaTaninir_TaninmayanSoylenir()
    {
        Kart(ImportField.EducationLevel, SheetCell.Of("LİSE MEZUNU")).EducationLevel.Should().Be(EducationLevel.HighSchool);
        Kart(ImportField.EducationLevel, SheetCell.Of("Önlisans")).EducationLevel.Should().Be(EducationLevel.College);
        Kart(ImportField.EducationLevel, SheetCell.Of("MYO")).EducationLevel.Should().Be(EducationLevel.College);
        Kart(ImportField.EducationLevel, SheetCell.Of("Üniversite mezunu")).EducationLevel.Should().Be(EducationLevel.University);
        Kart(ImportField.EducationLevel, SheetCell.Of("Yüksekokul ya da üniversite")).EducationLevel.Should().Be(EducationLevel.HigherEducation);
        Kart(ImportField.Gender, SheetCell.Of("BAYAN")).Gender.Should().Be(Gender.Female);
        Kart(ImportField.Gender, SheetCell.Of("e")).Gender.Should().Be(Gender.Male);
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

        var duzeltilen = AdSoyad("Ayşe Yılmaz Kaya", 2);
        (duzeltilen.Card.FirstName, duzeltilen.Card.LastName).Should().Be(("Ayşe", "Yılmaz Kaya"));
        AdSoyad("Ayşe Yılmaz", 5).Card.FirstName.Should().Be("Ayşe", "dosya değişmişse ad boş kalmaz");

        ParsedRow AdSoyad(string metin, int soyad = 1) => new EmployeeRowParser(
                new Dictionary<ImportField, int> { [ImportField.FullName] = 1, [ImportField.HireDate] = 0 }, _kurallar, Meslekler,
                new ImportChoices { SurnameWords = new Dictionary<int, int> { [2] = soyad } })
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
            .Concat(typeof(PayrollStatusValues).GetProperties().Select(alan => alan.Name))
            .Should().BeEquivalentTo(Enum.GetNames<ImportField>().Except(
            [
                nameof(ImportField.FullName),
                nameof(ImportField.Wage), nameof(ImportField.WageBasis), nameof(ImportField.WageKind), nameof(ImportField.IsMinimumWage),
            ]));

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
            (secim with { Choices = new() { WageFrom = new(2026, 11, 1) } }).RowIds(istek)(5),
            (secim with { Choices = new() { WorkType = WorkType.FullTime } }).RowIds(istek)(5),
            (secim with { Choices = new() { Status = Bos with { Disability = DisabilityDegree.None } } }).RowIds(istek)(5),
            (secim with { Choices = new() { SurnameWords = new Dictionary<int, int> { [5] = 2 } } }).RowIds(istek)(5),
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

    private static PayrollStatusValues Bos => new(null, null, null, null);

    private PayrollStatusValues? Durum(ImportField alan, SheetCell hucre)
    {
        var satir = Oku((alan, hucre));
        satir.Issues.Should().BeEmpty();
        return satir.Status;
    }

    private (string? Kod, string? Uyari) MeslekOku(SheetCell hucre)
    {
        var satir = Oku((ImportField.OccupationCode, hucre));
        satir.Issues.Should().BeEmpty();
        return (satir.Card.OccupationCode, satir.Notices.SingleOrDefault()?.Message);
    }

    private EmployeeCard Kart(ImportField alan, SheetCell hucre)
    {
        var satir = Oku((alan, hucre));
        satir.Issues.Should().BeEmpty();
        return satir.Card;
    }

    private string BosKalan(ImportField alan, SheetCell hucre)
    {
        var satir = Oku((alan, hucre));
        satir.Issues.Should().BeEmpty();
        var uyari = satir.Notices.Should().ContainSingle().Subject;
        uyari.Field.Should().Be(alan);
        return uyari.Message;
    }

    private string Hata(ImportField alan, SheetCell hucre)
    {
        var sorun = Oku((alan, hucre)).Issues.Should().ContainSingle().Subject;
        sorun.Field.Should().Be(alan);
        return sorun.Message;
    }

    /// <summary>Zorunlu alanları dolu bir satır; verilenler onların yerine geçer ya da eklenir.</summary>
    private ParsedRow Oku(params (ImportField Alan, SheetCell Hucre)[] hucreler) => Oku(new ImportChoices(), hucreler);

    private ParsedRow Oku(ImportChoices secim, params (ImportField Alan, SheetCell Hucre)[] hucreler)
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
        return new EmployeeRowParser(sutunlar, _kurallar, Meslekler, secim).Parse(new SheetRow(2, [.. satir.Values]));
    }
}
