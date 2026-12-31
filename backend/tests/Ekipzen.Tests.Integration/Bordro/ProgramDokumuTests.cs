using System.Net;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Infrastructure.Personnel.Import;
using Ekipzen.Infrastructure.Spreadsheets;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kapanis;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Kapanis.Kapanislar;

namespace Ekipzen.Tests.Integration.Bordro;

/// <summary>
/// Programın dökümü olduğu gibi yüklenir: tutarlar karşılaştırılır, önceki ayların matrahı girdilere dolar. Elle yazılana ve
/// onaylı aydan gelene dokunulmaz. Kişiler ve tutarlar uydurmadır.
/// </summary>
public sealed class ProgramDokumuTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const decimal Asgari = 28_075.50m;

    private static readonly string[] Tcler = ["10000000146", "10000000078", "10000000214"];

    [Fact]
    public async Task Dokum_OlduguGibiYuklenir_MatrahDolar_BordroTutar()
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        var burak = await EkleAsync(ayse, "Burak", "2026-10-05", 1);
        var ceren = await EkleAsync(ayse, "Ceren", "2026-11-01", 2);
        await ayse.Kapanis.KapatAsync();
        (await ayse.KisiAsync()).Payslips.Single().Refusals.Should().ContainSingle("önceki ayların matrahı bilinmiyor");

        var rapor = await YukleAsync(ayse,
            Satir("AYŞE YILMAZ", 0, 382_500m, 10), Satir("BURAK YILMAZ", 1, 33_150m, 1), Satir("CEREN YILMAZ", 2, 0m, 0));

        rapor.Should().BeEquivalentTo(new { Saved = 3, Problems = Array.Empty<object>(), Warnings = Array.Empty<object>() });
        rapor.TaxBases.Should().Equal(
            Dolan(ayse, "Ayşe", 382_500m, 10), Dolan(burak, "Burak", 33_150m, 1));
        (await ayse.AyAsync()).People.Select(k => (k.FirstName, k.Comparison)).Should().Equal(
            ("Ayşe", ComparisonState.Matches), ("Burak", ComparisonState.Matches), ("Ceren", ComparisonState.Matches));
        var kisi = await ayse.KisiAsync();
        (kisi.Payslips.Single().TaxBasesFrom, kisi.Entry.Values.TaxBasesFromStatement).Should().Be((TaxBaseSource.ExternalStatement, true));
        kisi.Payslips.Single().Comparison.Where(k => k.External is null).Select(k => k.Line).Should().BeEquivalentTo(
        [
            StatementLine.EmployeeUnemployment, StatementLine.IncomeTaxExemption, StatementLine.StampTaxExemption, StatementLine.Garnishments,
            StatementLine.OtherDeductions, StatementLine.EmployerPremium, StatementLine.EmployerUnemployment,
        ], "dosyada olmayan kalem karşılaştırılmaz");
        kisi.Payslips.Single().Comparison.Single(k => k.Line == StatementLine.EmployerPremiumAndUnemployment)
            .Calculated.Should().Be(kisi.Payslips.Single().Amounts!.EmployerPremium + kisi.Payslips.Single().Amounts!.EmployerUnemployment);
    }

    /// <summary>Güvenle bulunamayan istisna matrahı tahmin edilmez; vergi matrahı da tek başına yazılmaz.</summary>
    [Fact]
    public async Task IstisnaMatrahiBulunamazsa_IkisiDeYazilmaz_NedeniSoylenir()
    {
        var ayse = await KisiAsync("Ayşe", "2026-10-05", 0);
        await ayse.Kapanis.KapatAsync();

        // Program yıl içindeki başka işyerini de saymış: istisnası on ayın matrahıyla.
        var rapor = await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 33_150m, 10));

        rapor.TaxBases.Should().Equal(Dolan(ayse, "Ayşe", 33_150m, 1) with { Result = TaxBaseImport.NeedsEntry, Doubt = TaxBaseDoubt.IncomeTaxDiffers });
        var kisi = await ayse.KisiAsync();
        (kisi.Entry.Version, kisi.Entry.Values.HasTaxBases, kisi.External.Amounts.Count).Should().Be((null, false, 10));
    }

    /// <summary>Elle yazılmış matrah aynıysa söylenecek bir şey yoktur, başkaysa farkı söylenir; ikisinde de kayıt değişmez.</summary>
    [Theory]
    [InlineData(382_500, null)]
    [InlineData(382_500.05, null)]
    [InlineData(380_000, TaxBaseImport.DiffersFromEntered)]
    public async Task ElleYazilanMatraha_Dokunulmaz(decimal yazilan, TaxBaseImport? beklenen)
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        await Hesaplar.TamamAsync(ayse.GirdiYazAsync(new MonthlyPayValues
        {
            TaxBaseBefore = yazilan, MinimumWageTaxBaseBefore = 280_000m, Bonus = 100m, TaxBasesFromStatement = true,
        }));
        await ayse.Kapanis.KapatAsync();
        var once = (await ayse.KisiAsync()).Entry;

        var rapor = await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 382_500m, 10));

        rapor.TaxBases.Select(m => ((TaxBaseImport?)m.Result, m.Current)).Should().Equal(
            beklenen is null ? [] : [(beklenen, (decimal?)yazilan)]);
        var sonra = (await ayse.KisiAsync()).Entry;
        sonra.Should().BeEquivalentTo(once);
        sonra.Values.TaxBasesFromStatement.Should().BeFalse("isteğin işaretine bakılmaz");
    }

    /// <summary>Dosyadan dolan matrahı düzeltilmiş dosya değiştirir; kişi araya girip değiştirdiyse artık onundur.</summary>
    [Fact]
    public async Task DosyadanDolan_YeniDosyaylaDuzelir_KisiDegistirinceOnunOlur()
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        await Hesaplar.TamamAsync(ayse.GirdiYazAsync(new MonthlyPayValues { OtherDeductions = 0m, Bonus = 0m }));
        await ayse.Kapanis.KapatAsync();
        await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 380_000m, 10));
        var ilk = (await ayse.KisiAsync()).Entry;
        ilk.Values.TaxBaseBefore.Should().Be(380_000m);

        var ayni = await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 380_000m, 10));
        ayni.TaxBases.Single().Result.Should().Be(TaxBaseImport.Filled);
        (await ayse.KisiAsync()).Entry.Should().BeEquivalentTo(ilk, "aynı dosya girdinin sürümünü eskitmez");

        await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 382_500m, 10));
        var ikinci = (await ayse.KisiAsync()).Entry;
        (ikinci.Values.TaxBaseBefore, ikinci.Values.MinimumWageTaxBaseBefore).Should().Be((382_500m, 10 * Asgari));

        await Hesaplar.TamamAsync(ayse.GirdiYazAsync(ikinci.Values with { TransportAllowance = 50m }, surum: ikinci.Version));
        var ucuncu = (await ayse.KisiAsync()).Entry;
        ucuncu.Values.TaxBasesFromStatement.Should().BeTrue("yalnız yol parası değişti");

        await Hesaplar.TamamAsync(ayse.GirdiYazAsync(ucuncu.Values with { TaxBaseBefore = 381_000m }, surum: ucuncu.Version));
        (await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 382_500m, 10))).TaxBases.Single().Should().BeEquivalentTo(
            new { Result = TaxBaseImport.DiffersFromEntered, Current = 381_000m });
    }

    /// <summary>Yeni dosyadan güvenle bulunamıyorsa eski dosyanın matrahı da kalmaz; kişinin yazdığı öteki girdiler durur.</summary>
    [Fact]
    public async Task YeniDosyadanBulunamazsa_EskiDosyadanDolanKalkar()
    {
        var ayse = await KisiAsync("Ayşe", "2026-10-05", 0);
        await Hesaplar.TamamAsync(ayse.GirdiYazAsync(new MonthlyPayValues { Bonus = 500m }));
        await ayse.Kapanis.KapatAsync();
        await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 33_150m, 1));
        (await ayse.KisiAsync()).Entry.Values.HasTaxBases.Should().BeTrue();

        (await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 33_150m, 10))).TaxBases.Single().Result.Should().Be(TaxBaseImport.Removed);
        (await ayse.KisiAsync()).Entry.Values.Should().BeEquivalentTo(new MonthlyPayValues { Bonus = 500m });

        (await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 33_150m, 10))).TaxBases.Single().Result.Should().Be(TaxBaseImport.NeedsEntry, "silinecek matrah kalmadı");
    }

    /// <summary>Önceki ayın onaylı bordrosu varsa matrah ondan gelir; dosyadaki yalnız karşılaştırılır.</summary>
    [Theory]
    [InlineData(382_500, null)]
    [InlineData(300_000, TaxBaseImport.DiffersFromPayroll)]
    public async Task OnayliOncekiAydanGeleneDokunulmaz(decimal dosyadaki, TaxBaseImport? beklenen)
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        await Hesaplar.TamamAsync(ayse.GirdiYazAsync(Bordrolar.MatrahOf(Bordrolar.Ekim), Bordrolar.Ekim));
        var musavir = await ayse.MusavirAsync();
        await ayse.Kapanis.KapatAsync(Bordrolar.Ekim);
        await musavir.OnaylaAsync(Bordrolar.Ekim);
        await ayse.Kapanis.KapatAsync();

        var rapor = await YukleAsync(musavir, Satir("AYŞE YILMAZ", 0, dosyadaki, 10));

        rapor.TaxBases.Select(m => ((TaxBaseImport?)m.Result, m.Current)).Should().Equal(
            beklenen is null ? [] : [(beklenen, (decimal?)382_500m)]);
        var kisi = await ayse.KisiAsync();
        (kisi.Entry.Version, kisi.Payslips.Single().TaxBasesFrom).Should().Be((null, TaxBaseSource.EarlierPayroll));
    }

    [Fact]
    public async Task BaskaAyinDosyasi_AcikVeOnayliAy_HicbirSeyYazmadanReddedilir()
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        var satir = Satir("AYŞE YILMAZ", 0, 382_500m, 10);
        await ReddedilirAsync(ayse.DosyaYukleAsync(Dokum("KASIM / 2026", satir)), HttpStatusCode.Conflict, "month_not_closed");
        await ayse.Kapanis.KapatAsync();
        await ReddedilirAsync(ayse.DosyaYukleAsync(Dokum("EKİM / 2026", satir)), HttpStatusCode.BadRequest);
        (await ayse.KisiAsync()).External.Amounts.Should().BeEmpty();

        await YukleAsync(ayse, satir);
        await (await ayse.MusavirAsync()).OnaylaAsync();
        await ReddedilirAsync(ayse.DosyaYukleAsync(Dokum("KASIM / 2026", satir)), HttpStatusCode.Conflict, "payroll_approved");
    }

    /// <summary>
    /// Aynı anda iki dosya, bir elle yazma ve bir onay: sonuç her zaman birinin ötekinden önce geldiği sonuçtur. Elle kaydedilen
    /// matrah hiçbir sırada kaybolmaz.
    /// </summary>
    [Fact]
    public async Task AyniAndaIkiDosyaVeElleYazma_BirbiriniEzmez()
    {
        for (var tur = 0; tur < 8; tur++)
        {
            var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
            var burak = await EkleAsync(ayse, "Burak", "2026-10-05", 1);
            await ayse.Kapanis.KapatAsync();
            var musavir = await ayse.MusavirAsync();
            var ozet = (await musavir.AyAsync()).Fingerprint;
            byte[] Dosya(decimal ayseninki) => Dokum(
                "KASIM / 2026", Satir("AYŞE YILMAZ", 0, ayseninki, 10), Satir("BURAK YILMAZ", 1, 33_150m, 1));

            var yanitlar = await Task.WhenAll(
                ayse.DosyaYukleAsync(Dosya(382_500m)), musavir.DosyaYukleAsync(Dosya(380_000m)),
                ayse.GirdiYazAsync(new MonthlyPayValues { TaxBaseBefore = 1_000m, MinimumWageTaxBaseBefore = 1_000m }),
                musavir.OnaylaDeneAsync(ozet));

            yanitlar.Take(2).Should().OnlyContain(y => y.StatusCode == HttpStatusCode.OK);
            yanitlar[3].StatusCode.Should().Be(HttpStatusCode.Conflict, "önce gelse de hesaplanan kimse yoktu, sonra gelse özet değişti");
            var (matrah, dokum) = ((await ayse.KisiAsync()).Entry.Values, (await ayse.KisiAsync()).External.Amounts);
            var yilici = dokum.Single(t => t.Line == StatementLine.CumulativeTaxBase).Amount - dokum.Single(t => t.Line == StatementLine.TaxBase).Amount;
            var elle = yanitlar[2].StatusCode;
            elle.Should().BeOneOf(HttpStatusCode.NoContent, HttpStatusCode.Conflict);
            matrah.TaxBasesFromStatement.Should().Be(elle == HttpStatusCode.Conflict);
            matrah.TaxBaseBefore.Should().Be(elle == HttpStatusCode.NoContent ? 1_000m : yilici, "matrah ile döküm aynı dosyadandır");
            (await burak.KisiAsync()).Entry.Values.TaxBaseBefore.Should().Be(33_150m);
        }
    }

    /// <summary>
    /// Karar kişinin kaydına dayanır: kapanışta donan istisna, yılın önceki aylarındaki durum ve eski çalışma dönemi. Üçünde de
    /// dökümde kesilen vergi tuttuğu halde matrah yazılmaz.
    /// </summary>
    [Fact]
    public async Task IstisnaDurumuVeEskiDonem_KisininKaydindanOkunur()
    {
        var istisnasiz = Kapanislar.Durum with { AppliesMinimumWageExemption = false };
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        await Hesaplar.TamamAsync(ayse.Kapanis.DurumYazAsync("2026-11", istisnasiz));
        var burak = await EkleAsync(ayse, "Burak", "2025-01-06", 1);
        await Hesaplar.TamamAsync(burak.Kapanis.DurumYazAsync("2026-05", istisnasiz));
        await Hesaplar.TamamAsync(burak.Kapanis.DurumYazAsync("2026-08"));
        var ceren = await EkleAsync(ayse, "Ceren", "2025-01-06", 2);
        await ceren.Kapanis.CikipDonsunAsync("2026-03-31", "2026-10-05");
        await Hesaplar.TamamAsync(ceren.Kapanis.Hesap.UcretYazAsync("2026-10", 45_000m));
        await Hesaplar.TamamAsync(ceren.Kapanis.DurumYazAsync("2026-10"));
        await ayse.Kapanis.KapatAsync();

        var rapor = await YukleAsync(ayse,
            Satir("AYŞE YILMAZ", 0, 382_500m, 10), Satir("BURAK YILMAZ", 1, 382_500m, 10), Satir("CEREN YILMAZ", 2, 153_000m, 4));

        rapor.TaxBases.Select(m => (m.FirstName, m.Result, m.Doubt)).Should().Equal(
            ("Ayşe", TaxBaseImport.NeedsEntry, TaxBaseDoubt.ExemptionNotApplied),
            ("Burak", TaxBaseImport.NeedsEntry, TaxBaseDoubt.ExemptionNotApplied),
            ("Ceren", TaxBaseImport.NeedsEntry, TaxBaseDoubt.Rehired));
    }

    /// <summary>Yıl içi toplam iki satırı da sayıyor olabilir; ilk satırdan çıkan matrah öteki satırın bu ayki matrahını da taşır.</summary>
    /// <param name="okunamayan">Hangi satırın bir tutarı okunamıyor; 0 ise ikisi de okunur.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task IkiSatiriOlanKisi_MatrahiYazilmaz(int okunamayan)
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        await ayse.Kapanis.KapatAsync();
        await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 300_000m, 10));

        object?[][] satirlar = [Satir("AYŞE YILMAZ", 0, 312_750m, 10), Satir("AYŞE YILMAZ", 0, 312_750m, 10)];
        if (okunamayan > 0)
        {
            satirlar[okunamayan - 1][11] = "yok";
        }

        var rapor = await YukleAsync(ayse, satirlar);

        (rapor.Saved, rapor.Problems.Single().Row).Should().Be((1, okunamayan == 1 ? 13 : 14));
        rapor.TaxBases.Single().Should().BeEquivalentTo(new { Result = TaxBaseImport.Removed, Doubt = TaxBaseDoubt.SeveralRows });
        (await ayse.KisiAsync()).Entry.Values.HasTaxBases.Should().BeFalse();
    }

    /// <summary>Şablon ayını taşır: ekimin şablonu kasıma yüklenemez. Ayı okunamayan dosya yazılır, ama söylenir.</summary>
    [Fact]
    public async Task Sablon_AyiniTasir_AyiOkunamayanDosyaSoylenir()
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        await ayse.Kapanis.KapatAsync(Bordrolar.Ekim);
        await ayse.Kapanis.KapatAsync();
        var ekim = await (await ayse.SablonAsync(Bordrolar.Ekim)).Content.ReadAsByteArrayAsync();
        var sayfa = new ExcelFileReader(TimeProvider.System, NullLogger<ExcelFileReader>.Instance).Read(ekim, 5).Single();
        IReadOnlyList<IReadOnlyList<OutputCell>> dolu = [Yaz(["TC", "Net"]), Yaz([Tcler[0], 5m])];
        var yanit = await ayse.DosyaYukleAsync(XlsxWriter.Write(new OutputSheet(sayfa.Name, dolu)));
        (yanit.StatusCode, (await yanit.Content.ReadAsStringAsync()).Contains("Ekim 2026")).Should().Be((HttpStatusCode.BadRequest, true));

        (await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 382_500m, 10))).MonthStated.Should().BeTrue();
        var aysiz = await ayse.DosyaYukleAsync(XlsxWriter.Write(new OutputSheet("Sayfa1", dolu)));
        (await OkuAsync<ExternalImportReport>(aysiz)).MonthStated.Should().BeFalse();
    }

    /// <summary>Çelişen dökümün tutarları karşılaştırılır, ama ondan matrah çıkarılmaz.</summary>
    [Fact]
    public async Task YilToplamiKucukDokum_VeOzelKesinti_Uyarilir()
    {
        var ayse = await KisiAsync("Ayşe", "2025-01-06", 0);
        await ayse.Kapanis.KapatAsync();
        await YukleAsync(ayse, Satir("AYŞE YILMAZ", 0, 382_500m, 10));
        var satir = Satir("AYŞE YILMAZ", 0, 0m, 10);
        (satir[18], satir[22]) = (100m, 250m);

        var rapor = await YukleAsync(ayse, satir);

        (rapor.Saved, rapor.Warnings.Count, rapor.TaxBases.Count).Should().Be((1, 2, 0));
        rapor.Warnings.Should().OnlyContain(u => u.Row == 13);
        (await ayse.KisiAsync()).Entry.Values.TaxBaseBefore.Should().Be(382_500m, "uyarı girdilerdekine dokunulmadığını söyler");
    }

    private async Task<Bordrolar> KisiAsync(string ad, string giris, int tc)
    {
        var kapanis = await HazirAsync(fikstur, giris);
        var kisi = new Bordrolar(kapanis);
        await Hesaplar.TamamAsync(kisi.AyarYazAsync());
        await TcYazAsync(kisi, tc);
        return kisi;
    }

    private static async Task<Bordrolar> EkleAsync(Bordrolar firma, string ad, string giris, int tc)
    {
        var kisi = new Bordrolar(await firma.Kapanis.PersonelAsync(ad, giris));
        await TcYazAsync(kisi, tc);
        return kisi;
    }

    private static async Task TcYazAsync(Bordrolar kisi, int tc)
    {
        var kart = await kisi.Kapanis.Izin.KartAsync();
        (await kisi.Kapanis.Izin.KartiDuzeltAsync(kart, kart.Employee with { NationalId = Tcler[tc] })).EnsureSuccessStatusCode();
    }

    private static ImportedTaxBase Dolan(Bordrolar kisi, string ad, decimal matrah, int ay) =>
        new(kisi.Personel, ad, "Yılmaz", TaxBaseImport.Filled, matrah, ay * Asgari, ay, null, null);

    private static async Task<ExternalImportReport> YukleAsync(Bordrolar kisi, params object?[][] satirlar)
    {
        var yanit = await kisi.DosyaYukleAsync(Dokum("KASIM / 2026", satirlar));
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return await OkuAsync<ExternalImportReport>(yanit);
    }

    /// <summary>45.000 lira brüt ücretlinin kasımı, müşavirin programı hesaplamış gibi.</summary>
    /// <param name="ad">Dosyadaki ad.</param>
    /// <param name="tc">Kişinin <see cref="Tcler"/> içindeki yeri.</param>
    /// <param name="onceki">Önceki ayların vergi matrahı.</param>
    /// <param name="istisnaAyi">Programın istisnayı kaç aydır uyguladığı.</param>
    private static object?[] Satir(string ad, int tc, decimal onceki, int istisnaAyi)
    {
        var b = new PayrollCalculator(StatutoryCalendar.Official).Calculate(new PayrollInput
        {
            Month = new DateOnly(2026, 11, 1), Profile = WorkerProfile.Standard, MonthlyWage = 45_000m, Basis = WageBasis.Gross, PremiumDays = 30,
            Disability = DisabilityDegree.None, EmployerDiscount = EmployerDiscount.General, AppliesMinimumWageExemption = true,
            TaxBaseBefore = onceki, MinimumWageTaxBaseBefore = istisnaAyi * Asgari,
        }).Statement!;
        return
        [
            tc + 1, ad, Tcler[tc], " ", "2025-01-06", " ", "05510", "1.500,00G", 30, 0, b.GrossPay, b.GrossPay, 0m, b.PremiumBase,
            b.EmployerPremium + b.EmployerUnemployment, b.EmployeePremium, 0m, b.TaxBase, b.CumulativeTaxBase, b.IncomeTax, b.IncomeTax, b.StampTax,
            0m, b.AmountPayable, b.NetPay, 25, 37_500m, 5, 7_500m,
        ];
    }

    /// <summary>Üstte firma bilgisi, 12. satırda başlık, altta toplam satırı, ikinci sayfada kazanç toplamları.</summary>
    private static byte[] Dokum(string ay, params object?[][] satirlar) => XlsxWriter.Write(
        new OutputSheet($"2026-{ay.Split(' ')[0]}  AYI MAAŞ BORDROSU",
        [
            [OutputCell.Of("MAAŞ BORDROSU")], .. Enumerable.Repeat(Yaz(["Kurum", " ", "Örnek Ltd. Şti."]), 9), Yaz([" ", "Ay / Yıl", " ", ay]),
            Yaz(
            [
                "#", "Adı Soyadı", "TCKN", "Eksik Gün ", "Giriş T", "Çıkış T", "Kanun", "Ücret G/S", "T.Gün", "İz.Gün", "Nor.Kazanç", "Top.Kazanç",
                "Diğ.Kazanç", "SSK M.", "SSK İşveren", "SSK İşçi", "AGİ", "G.V.M", "Top.GVM", "Gel.Ver.", "Kalan GV", "Damga V", "Öz.Kesinti",
                "N.Ödenen", "Net Kazanç", "Normal Gün", " ", "Hafta Tatili", " ", "İmza",
            ]),
            .. satirlar.Select(Yaz), Yaz([" ", "Toplamlar:", " ", .. satirlar[0].Skip(3)]),
        ]) { Merged = [new MergedCells(0, 0, 24), new MergedCells(11, 25, 26)] },
        new OutputSheet("KAZANÇ KESİNTİ TOPLAMLARI", [Yaz(["Kazançlar", "Tutar"]), Yaz(["Net", 1m]), Yaz(["Toplam", 1m])]));

    private static IReadOnlyList<OutputCell> Yaz(object?[] satir) =>
    [
        .. satir.Select(deger => deger switch
        {
            int sayi => OutputCell.Of(sayi),
            decimal tutar => OutputCell.Amount(tutar),
            _ => OutputCell.Of((string?)deger),
        }),
    ];
}
