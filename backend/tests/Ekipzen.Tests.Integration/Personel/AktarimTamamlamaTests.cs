using System.Globalization;
using System.Net;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kapanis;
using Ekipzen.Tests.Integration.Kimlik;
using Ekipzen.Tests.Unit.Personel.Aktarim;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.Personel;

/// <summary>
/// Bordro programından alınan on dört sütunlu personel listesi: kartlar ve ücretler Excel'de düzeltme yapılmadan gelir,
/// kayıtlı kişinin yalnız boş bilgileri dolar. Kişiler ve numaralar uydurmadır.
/// </summary>
public sealed class AktarimTamamlamaTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Tc = "11111111110";
    private const string BaskaTc = "22222222220";
    private const string Iban = "TR330006100519786457841326";
    private const string Hesap = "87654321";

    private static readonly string[] Basliklar =
    [
        "#", "Adı Soyadı", "TC Kimlik No", "SSK Sicil No", "Giriş Tarihi", "Çıkış Tarihi", "Asgari Ücretli", "Ücret", "N/B", "Nevi",
        "Banka Adı", "Şube Kodu", "Banka Hesap No", "Meslek Kodu",
    ];

    private static readonly DateOnly Kasim = Tarih("2026-11-01");

    /// <summary>Ay seçilmiş, toplu alanların hepsi verilmiş aktarım.</summary>
    private static readonly Dictionary<string, string> Secilenler = new()
    {
        ["wageFrom"] = "2026-11-01", ["workType"] = "FullTime", ["insurance"] = "FullCoverage", ["incentive"] = "05510", ["disability"] = "None",
        ["appliesMinimumWageExemption"] = "true",
    };

    private static readonly byte[] Liste = Dosya(
        [1, "Ayşe Nur Yılmaz", Tc, Tc, Gun("2024-03-04"), null, "Hayır", 45_678.9, "N", "Aylık", "Örnek Bankası", "0123", Iban, "2411.05"],
        [2, "Işık Kaya", 22222222220d, 22222222220d, "05.01.2026", "", "Evet", 0, "B", "Aylık", "Örnek Bankası", 45, 87654321, "5223.01 - Ahşap Malzemeler Satış Elemanı"],
        [3, "Derya Uz Demir", "33333333330", "", Gun("2025-02-03"), Gun("2026-10-15"), "Hayır", 40_000, "N", "Aylık", "", "", "", "9999.99"],
        [4, "Can Er", "44444444440", "", Gun("2025-02-03"), "", "Hayır", 1_500, "N", "Günlük", "", "", "", ""]);

    /// <summary>
    /// "Bitti" tanımı: liste boş firmaya ve aynı kişilerin yalnız adı ile girişi yazılmış firmaya aktarılır, ikisinde de sonuç
    /// aynıdır; ikinci aktarım hiçbir satıra yazmaz.
    /// </summary>
    [Fact]
    public async Task Liste_BosFirmada_VeAdlariKayitliFirmada_AyniSonucuVerir_YinelenincaDegismez()
    {
        var (bos, dolu) = (await MasaAsync(), await MasaAsync());
        foreach (var (ad, soyad, giris) in new[]
        {
            ("Ayşe Nur", "Yılmaz", "2024-03-04"), ("Işık", "Kaya", "2026-01-05"), ("Derya", "Uz Demir", "2025-02-03"), ("Can", "Er", "2025-02-03"),
        })
        {
            await dolu.EkleAsync(new EmployeeCard { FirstName = ad, LastName = soyad, HireDate = Tarih(giris) });
        }

        foreach (var masa in new[] { bos, dolu })
        {
            var secim = await masa.TaninanAsync(Liste) with { Ekler = new(Secilenler) { ["surnameWords[4]"] = "2" } };
            var onizleme = await masa.OnizleAsync(secim);
            (await masa.SayAsync()).Should().Be(masa == bos ? 0 : 4, "önizleme hiçbir şey yazmaz");

            var sonuc = await masa.AktarAsync(secim);

            sonuc.Should().AllSatisfy(s => s.Status.Should().Be(masa == bos ? ImportRowStatus.Added : ImportRowStatus.Completed));
            sonuc.Should().BeEquivalentTo(onizleme, o => o.Excluding(s => s.Status).Excluding(s => s.EmployeeId), "önizleme ne yazılacağını söyler");
            sonuc.Select(s => s.Wage).Should().Equal(
                new ImportWageDto(Kasim, 45_678.90m, WageBasis.Net), new ImportWageDto(Kasim, 33_030m, WageBasis.Gross), null, null);
            sonuc.Select(s => string.Join(' ', s.Notices.Select(u => $"{u.Field}: {u.Message}"))).Should().SatisfyRespectively(
                ilk => ilk.Should().BeEmpty(),
                ikinci => ikinci.Should().BeEmpty(),
                ucuncu => ucuncu.Should().Be("OccupationCode: Bu meslek kodu SGK listesinde yok, boş bırakıldı. Kartından, listede arayıp seçin. Wage: Kişi bu aydan önce ayrılmış."),
                dorduncu => dorduncu.Should().StartWith("Wage: Ücret günlük."));
            await DogrulaAsync(masa, [.. sonuc.Select(s => s.EmployeeId!.Value)]);

            var once = await HepsiAsync(masa);
            once.Should().NotContainAny(Tc, BaskaTc, Hesap, "0006100519", "45678").And.Contain("2411.05", "numaralar ve ücret şifreli durur");
            var ikinci = await masa.AktarAsync(secim);
            ikinci.Should().AllSatisfy(s => (s.Status, s.Written.Count, s.Differences.Count, s.Wage).Should().Be((ImportRowStatus.Existing, 0, 0, null)));
            (await HepsiAsync(masa)).Should().Be(once, "ikinci aktarım hiçbir satıra yazmaz");
        }
    }

    /// <summary>Kabul ölçütü: dolu alan hiçbir zaman değişmez, farkı söylenir; kayıtlı ücret ve sonraki zam da kalır.</summary>
    [Fact]
    public async Task DoluAlanVeKayitliUcret_Degismez_FarkiSoylenir()
    {
        var ayse = await Kapanislar.HazirAsync(fikstur);
        var masa = Masa(ayse);
        await EkKazanc.Hesaplar.TamamAsync(ayse.Hesap.UcretYazAsync("2026-12", 60_000m));
        var kart = await ayse.Izin.KartAsync();
        await ayse.Izin.KartiDuzeltAsync(kart, kart.Employee with { BankName = "Başka Banka", JobTitle = "Uzman" });
        var ucretler = await masa.UcretlerAsync(ayse.Izin.Personel);
        var durumlar = await masa.DurumlarAsync(ayse.Izin.Personel);

        var satir = (await AktarAsync(masa, new() { ["wageFrom"] = "2026-11-01", ["insurance"] = "SupportPremium" },
            [1, "AYŞE YILMAZ", Tc, "123", Gun("2025-01-06"), null, "Hayır", 50_000, "B", "Aylık", "Örnek Bankası", "0123", Hesap, "2411.05"])).Single();

        satir.Status.Should().Be(ImportRowStatus.Completed);
        satir.Written.Should().BeEquivalentTo([ImportField.NationalId, ImportField.InsuranceNumber, ImportField.OccupationCode]);
        satir.Differences.Should().BeEquivalentTo(
            [ImportField.BankName, ImportField.BankBranch, ImportField.BankAccountNumber, ImportField.Insurance, ImportField.Wage]);
        (await ayse.Izin.KartAsync()).Employee.Should().Be(kart.Employee with
        {
            BankName = "Başka Banka", JobTitle = "Uzman", NationalId = Tc, InsuranceNumber = "123", OccupationCode = "2411.05",
        });
        (await masa.UcretlerAsync(ayse.Izin.Personel)).Should().Equal(ucretler);
        (await masa.DurumlarAsync(ayse.Izin.Personel)).Should().BeEquivalentTo(durumlar);
    }

    /// <summary>Dosya tarih söylemez: birden çok tarihte kaydı olanın hangi kaydının tamamlanacağı bilinemez.</summary>
    [Fact]
    public async Task SigortaDurumu_TekKayitsaTamamlanir_CoksaDokunulmaz()
    {
        var ayse = await Kapanislar.HazirAsync(fikstur);
        var burak = await ayse.PersonelAsync("Burak");
        var eksik = Kapanislar.Durum with { Disability = null };
        await EkKazanc.Hesaplar.TamamAsync(ayse.DurumYazAsync("2025-01", eksik, (await ayse.DurumAsync("2025-01")).Version));
        await EkKazanc.Hesaplar.TamamAsync(burak.DurumYazAsync("2026-06", eksik));
        object?[] Satir(string ad) => [1, $"{ad} Yılmaz", "", "", Gun("2025-01-06"), null, "", "", "", "", "", "", Hesap, ""];

        var sonuc = await AktarAsync(Masa(ayse), new() { ["wageFrom"] = "2026-11-01", ["disability"] = "None" }, Satir("Ayşe"), Satir("Burak"));

        sonuc[0].Written.Should().BeEquivalentTo([ImportField.BankAccountNumber, ImportField.Disability]);
        (await ayse.DurumAsync("2025-01")).Values.Should().Be(Kapanislar.Durum);
        sonuc[1].Written.Should().Equal(ImportField.BankAccountNumber);
        sonuc[1].Notices.Should().ContainSingle(u => u.Field == ImportField.Disability).Which.Message.Should().StartWith("Kişinin birden çok tarihte");
        (await burak.DurumAsync("2026-06")).Values.Should().Be(eksik);
    }

    /// <summary>Kabul ölçütü: kim olduğu kesin değilse kimsenin kartına dokunulmaz.</summary>
    [Fact]
    public async Task AyniAdVeGirisliler_BirbirineKarismaz()
    {
        var masa = await MasaAsync();
        EmployeeCard Kart(string ad, string? tc = null) => new() { FirstName = ad, LastName = "Kaya", HireDate = Tarih("2025-02-03"), NationalId = tc };
        await masa.EkleAsync(Kart("Ali"));
        await masa.EkleAsync(Kart("Ali"));
        await masa.EkleAsync(Kart("Veli"));
        var belli = await masa.EkleAsync(Kart("Ece", "44444444440"));
        await masa.EkleAsync(Kart("Ece"));
        var once = await HepsiAsync(masa);

        var sonuc = await AktarAsync(masa, new(Secilenler),
            [1, "Ali Kaya", Tc, "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""],
            [2, "Veli Kaya", BaskaTc, "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""],
            [3, "VELİ KAYA", "33333333330", "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""]);

        sonuc.Should().AllSatisfy(s =>
        {
            (s.Status, s.EmployeeId, s.Written.Count, s.Wage).Should().Be((ImportRowStatus.Existing, null, 0, null));
            s.Note.Should().StartWith("Aynı ad ve işe giriş tarihiyle birden çok kişi var");
        });
        (await HepsiAsync(masa)).Should().Be(once);

        // Numarası kartında yazan kesindir.
        var kesin = await AktarAsync(masa, new(Secilenler),
            [1, "Ece Kaya", "44444444440", "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""]);
        (kesin.Single().Status, kesin.Single().EmployeeId).Should().Be((ImportRowStatus.Completed, belli.Id));
    }

    /// <summary>Çıkıp dönen kişinin kartı yeni dönemini anlatır: eski dönemin satırı ona hiçbir şey yazmaz, yenisininki yazar.</summary>
    [Fact]
    public async Task CikipDonenKisi_YalnizSurenDonemininSatiriylaTamamlanir()
    {
        var ayse = await Kapanislar.HazirAsync(fikstur);
        await ayse.CikipDonsunAsync("2026-03-31", "2026-06-15");
        var masa = Masa(ayse);
        var once = await HepsiAsync(masa);

        var eski = (await AktarAsync(masa, new(Secilenler),
            [1, "Ayşe Yılmaz", "", "", Gun("2025-01-06"), Gun("2026-03-31"), "Hayır", 50_000, "N", "Aylık", "", "", Hesap, ""])).Single();

        (eski.Status, eski.EmployeeId, eski.Note).Should().Be((
            ImportRowStatus.Existing, ayse.Izin.Personel,
            "Aynı ad ve işe giriş tarihiyle kayıtlı: Ayşe Yılmaz. Satır önceki çalışma dönemini anlatıyor, karta dokunulmaz."));
        (await HepsiAsync(masa)).Should().Be(once);

        var yeni = (await AktarAsync(masa, new(Secilenler) { ["wageFrom"] = "2026-01-01" },
            [1, "Ayşe Yılmaz", "", "", Gun("2026-06-15"), null, "Hayır", 50_000, "N", "Aylık", "", "", Hesap, ""])).Single();

        yeni.Wage.Should().Be(new ImportWageDto(Tarih("2026-06-01"), 50_000m, WageBasis.Net), "önceki dönemin ücreti bu dönemde geçmez, kayıt dönüş ayından başlar");
        (await masa.UcretlerAsync(ayse.Izin.Personel)).Should().HaveCount(2);
        (await masa.DurumlarAsync(ayse.Izin.Personel)).Select(d => d.EffectiveFrom).Should().BeEquivalentTo([Tarih("2025-01-01"), Tarih("2026-06-01")]);
    }

    /// <summary>Kabul ölçütü: kapanmış ay değişmez; onu değiştirecek bilgi nedeniyle söylenir, satırın kalanı ve öteki kişiler yazılır.</summary>
    [Fact]
    public async Task KapaliAyiDegistirecekBilgi_Yazilmaz_KalaniYazilir()
    {
        var ayse = await Kapanislar.HazirAsync(fikstur);
        var burak = await ayse.PersonelAsync("Burak");
        var kapanis = await ayse.KapatAsync();
        var sonradan = await ayse.Izin.PersonelEkleAsync("2025-01-06", "Can");
        var masa = Masa(ayse);

        // Ekrandan kapatılan ayda ücretsiz kişi kalmaz; aktarımın yine de donmuş aya yazmadığı böyle görünür.
        await TestSunucusu.CalistirAsync(ayse.Veritabani, $"DELETE EmployeeWages WHERE EmployeeId = {burak.Izin.Personel}; DELETE EmployeePayrollStatuses WHERE EmployeeId = {burak.Izin.Personel}");
        object?[] Satir(int no, string ad, object? cikis) =>
            [no, $"{ad} Yılmaz", "", "", Gun("2025-01-06"), cikis, "Hayır", 50_000, "B", "Aylık", "Örnek Bankası", "0123", Hesap, "2411.05"];

        var sonuc = await AktarAsync(masa, new(Secilenler), Satir(1, "Ayşe", Gun("2026-11-30")), Satir(2, "Burak", null), Satir(3, "Can", null));

        sonuc.Should().AllSatisfy(s => s.Status.Should().Be(ImportRowStatus.Completed));
        sonuc[0].Written.Should().BeEquivalentTo(
            [ImportField.BankName, ImportField.BankBranch, ImportField.BankAccountNumber, ImportField.OccupationCode, ImportField.WorkType]);
        sonuc[0].Notices.Should().ContainSingle().Which.Should().Be(new ImportIssue(
            ImportField.TerminationDate, "Kasım 2026 kapalı, ayrılış yazılmaz. Gerekiyorsa ayın kapanışını geri açıp yeniden aktarın."));
        sonuc[1].Notices.Select(u => u.Field).Should().Equal(ImportField.Insurance, ImportField.Wage);
        sonuc[1].Notices.Should().AllSatisfy(u => u.Message.Should().StartWith("Kasım 2026 kapalı ve değişmez, yazılmaz."));
        (await masa.UcretlerAsync(burak.Izin.Personel)).Should().BeEmpty();
        (sonuc[2].Notices.Count, sonuc[2].Wage).Should().Be((0, new ImportWageDto(Kasim, 50_000m, WageBasis.Gross)), "kapanıştan sonra eklenen kişi o ayda yoktur");
        (await masa.UcretlerAsync(sonradan.Personel)).Should().ContainSingle();

        // Kapalı aydan sonraki ay açıktır.
        var aralik = await AktarAsync(masa, new() { ["wageFrom"] = "2026-12-01" }, Satir(2, "Burak", null));
        aralik.Single().Wage!.EffectiveFrom.Should().Be(Tarih("2026-12-01"));
        (await ayse.AyAsync()).History.Should().ContainSingle();

        await ayse.GeriAcAsync(kapanis);
        var acilinca = await AktarAsync(masa, new(Secilenler), Satir(1, "Ayşe", Gun("2026-11-30")), Satir(2, "Burak", null));
        acilinca[0].Written.Should().Contain(ImportField.TerminationDate, "geri açılan ay kapalı sayılmaz");
        acilinca[1].Written.Should().Contain(ImportField.Insurance);
    }

    /// <summary>Kabul ölçütü: kartta yazan TC başkasının olabilir; ad tutmuyorsa ne ücret ne hesap o karta gider.</summary>
    [Fact]
    public async Task TcTutsaDaAdiFarkliKarta_Dokunulmaz_NedeniSoylenir()
    {
        var masa = await MasaAsync();
        await masa.EkleAsync(new EmployeeCard { FirstName = "Ayşe", LastName = "Kaya", HireDate = Tarih("2025-02-03"), NationalId = Tc });
        await masa.EkleAsync(new EmployeeCard { FirstName = "Ece Nur", LastName = "Er", HireDate = Tarih("2025-02-03"), NationalId = BaskaTc });
        var once = await HepsiAsync(masa);
        object?[] Satir(int no, string ad, string tc) => [no, ad, tc, "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""];

        foreach (var baskasi in new[] { "Mehmet Demir", "Mehmet Kaya" })
        {
            var satir = (await AktarAsync(masa, new(Secilenler), Satir(1, baskasi, Tc))).Single();
            (satir.Status, satir.Written.Count, satir.Wage).Should().Be((ImportRowStatus.Existing, 0, null), baskasi);
            satir.Note.Should().StartWith("Bu TC kimlik numarasıyla kayıtlı: Ayşe Kaya. Adı dosyadakinden farklı, karta dokunulmaz.");
        }

        (await HepsiAsync(masa)).Should().Be(once);

        // Soyadı değişen ya da adı bitişik yazılan aynı kişidir; hangi karta yazıldığı söylenir.
        var ayni = await AktarAsync(masa, new(Secilenler), Satir(1, "Ayşe Demir", Tc), Satir(2, "Ecenur Er", BaskaTc));
        ayni.Should().AllSatisfy(s => s.Status.Should().Be(ImportRowStatus.Completed));
        (ayni[0].Note, ayni[0].Differences.Single()).Should().Be(("Bu TC kimlik numarasıyla kayıtlı: Ayşe Kaya.", ImportField.LastName));
    }

    /// <summary>Kabul ölçütü: biri numarasıyla, öteki eski soyadıyla aynı karta denk gelen iki satırın hiçbiri yazılmaz.</summary>
    [Fact]
    public async Task AyniKartaDenkGelenIkiSatir_Yazilmaz_OtekilerYazilir()
    {
        var masa = await MasaAsync();
        await masa.EkleAsync(new EmployeeCard { FirstName = "Ayşe", LastName = "Kaya", HireDate = Tarih("2025-02-03"), NationalId = Tc });
        var once = await HepsiAsync(masa);
        object?[] Satir(int no, string ad, string tc, double ucret) =>
            [no, ad, tc, "", Gun("2025-02-03"), null, "Hayır", ucret, "N", "Aylık", "", "", Hesap, ""];
        object?[][] ikisi = [Satir(1, "Ayşe Demir", Tc, 50_000), Satir(2, "Ayşe Kaya", "", 60_000)];

        var sonuc = await AktarAsync(masa, new(Secilenler), ikisi);

        sonuc.Should().AllSatisfy(s =>
        {
            (s.Status, s.Written.Count, s.Wage).Should().Be((ImportRowStatus.Existing, 0, null));
            s.Note.Should().Contain("Ayşe Kaya. Dosyada bu kişiye denk gelen birden çok satır var, karta dokunulmadı.");
        });
        (await HepsiAsync(masa)).Should().Be(once);

        var ucuncuyle = await AktarAsync(masa, new(Secilenler), [.. ikisi, Satir(3, "Can Er", "", 45_000)]);
        ucuncuyle.Select(s => s.Status).Should().Equal(ImportRowStatus.Existing, ImportRowStatus.Existing, ImportRowStatus.Added);
    }

    [Theory]
    [InlineData("Işık Kaya", "Isik", "Kaya", "2025-02-03")]
    [InlineData("Ayşe Nur Er", "Aysenur", "Er", "2025-02-03")]
    [InlineData("Can Er", "Can", "Er", "2025-02-04")]
    public async Task BaskaYazilmisKayitliKisi_EklenmedenOnceUyarilir(string dosyadaki, string ad, string soyad, string giris)
    {
        var masa = await MasaAsync();
        await masa.EkleAsync(new EmployeeCard { FirstName = ad, LastName = soyad, HireDate = Tarih(giris) });
        var secim = await masa.TaninanAsync(Dosya(
            [1, dosyadaki, Tc, "", Gun("2025-02-03"), null, "", "", "", "", "", "", "", ""],
            [2, "Başka Biri", "", "", Gun("2025-02-03"), null, "", "", "", "", "", "", "", ""]));

        var onizleme = await masa.OnizleAsync(secim);

        onizleme.Should().AllSatisfy(s => s.Status.Should().Be(ImportRowStatus.New));
        onizleme[0].Notices.Should().ContainSingle(u => u.Field == ImportField.FirstName).Which.Message.Should().StartWith("Aynı ya da benzer adla kayıtlı biri var.");
        onizleme[1].Notices.Should().NotContain(u => u.Field == ImportField.FirstName);
    }

    /// <summary>Ayrılışı dosyada değil yalnız kartında yazan kişi.</summary>
    [Fact]
    public async Task KartindaAyrilmisKisiye_SonrakiAyinUcretiYazilmaz()
    {
        var masa = await MasaAsync();
        var kisi = await masa.EkleAsync(new EmployeeCard
        {
            FirstName = "Can", LastName = "Er", HireDate = Tarih("2025-02-03"), TerminationDate = Tarih("2026-10-15"),
        });

        var satir = (await AktarAsync(masa, new() { ["wageFrom"] = "2026-11-01" },
            [1, "Can Er", "", "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""])).Single();

        satir.Written.Should().Equal(ImportField.BankAccountNumber);
        satir.Notices.Should().ContainSingle().Which.Should().Be(new ImportIssue(ImportField.Wage, "Kişi bu aydan önce ayrılmış."));
        (await masa.UcretlerAsync(kisi.Id)).Should().BeEmpty();
    }

    /// <summary>
    /// Kabul ölçütü: aktarım kartları okuduktan yazana kadar, tek kişinin kartına, ücretine ya da iznine yazan işlem
    /// bekler. O işlemler personelin satırını numarasıyla kilitler.
    /// </summary>
    [Fact]
    public async Task AktarimSurerken_TekKisilikIslemBekler()
    {
        var masa = await MasaAsync();
        var kisi = await masa.EkleAsync(new EmployeeCard { FirstName = "Can", LastName = "Er", HireDate = Tarih("2025-02-03") });
        var durak = new Durak();
        await using var yavas = YavasUygulama(durak, "[CreationRequestId]");
        var aktarim = AktarAsync(masa with { Uygulama = yavas }, new() { ["wageFrom"] = "2026-11-01" },
            [1, "Can Er", "", "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", "", ""]);
        await durak.VarildiAsync();

        var kilitle = () => TestSunucusu.CalistirAsync(
            masa.Firma.DatabaseName, $"SET LOCK_TIMEOUT 0; SELECT Id FROM Employees WITH (UPDLOCK) WHERE Id = {kisi.Id}");
        const int beklemesiGerek = 1222;
        (await kilitle.Should().ThrowAsync<SqlException>()).Which.Number.Should().Be(beklemesiGerek);

        durak.Birak();
        (await aktarim).Single().Status.Should().Be(ImportRowStatus.Completed);
        await kilitle.Should().NotThrowAsync("aktarım bitince kilit kalkar");
    }

    /// <summary>Boş firmada kilitlenecek kart yoktur; ikinci aktarım yine de birincinin eklediklerini görmeden başlamaz.</summary>
    [Fact]
    public async Task BosFirmaya_AyniAndaIkiAktarim_KisiyiBirKezEkler()
    {
        var masa = await MasaAsync();
        var durak = new Durak();
        await using var yavas = YavasUygulama(durak, "INSERT INTO [Employees]");
        object?[] satir = [1, "Yeni Kişi", "", "", Gun("2025-02-03"), null, "", "", "", "", "", "", Hesap, ""];
        var ay = new Dictionary<string, string> { ["wageFrom"] = "2026-11-01" };
        var ilk = AktarAsync(masa with { Uygulama = yavas }, ay, satir);
        await durak.VarildiAsync();

        var ikinci = AktarAsync(masa, ay, satir);
        await Task.WhenAny(ikinci, Task.Delay(TimeSpan.FromSeconds(2)));
        durak.Birak();

        ((await ilk).Single().Status, (await ikinci).Single().Status).Should().Be((ImportRowStatus.Added, ImportRowStatus.Existing));
        (await masa.SayAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AyrilisindanSonraIzniOlan_AyrilisiYazilmadan_Tamamlanir()
    {
        var ayse = await Kapanislar.HazirAsync(fikstur);
        await ayse.Izin.OnaylaAsync(await ayse.Izin.GirAsync(IzinKarti("2026-10-05", "2026-10-06", "unpaid")));
        var masa = Masa(ayse);
        object?[] Satir(string cikis) => [1, "Ayşe Yılmaz", "", "", Gun("2025-01-06"), Gun(cikis), "", "", "", "", "", "", Hesap, ""];
        var ay = new Dictionary<string, string> { ["wageFrom"] = "2026-11-01" };

        var erken = (await AktarAsync(masa, ay, Satir("2026-10-05"))).Single();
        var uygun = (await AktarAsync(masa, ay, Satir("2026-10-06"))).Single();

        erken.Written.Should().Equal(ImportField.BankAccountNumber);
        erken.Notices.Should().ContainSingle(u => u.Field == ImportField.TerminationDate).Which.Message.Should().StartWith("Bu tarihten sonraya izin kaydı var");
        uygun.Written.Should().Equal(ImportField.TerminationDate);
        (await ayse.Izin.KartAsync()).Employee.TerminationDate.Should().Be(Tarih("2026-10-06"));
    }

    /// <summary>İki kişi aynı listeyi aynı anda aktarır: numarasız kişi iki kez eklenmez, ücreti iki kez yazılmaz.</summary>
    [Fact]
    public async Task AyniListe_AyniAndaIkiKezAktarilinca_HerSeyBirKezYazilir()
    {
        var masa = await MasaAsync();
        await masa.EkleAsync(new EmployeeCard { FirstName = "Kayıtlı", LastName = "Kişi", HireDate = Tarih("2025-02-03") });
        object?[][] satirlar =
        [
            [1, "Yeni Kişi", "", "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""],
            [2, "Kayıtlı Kişi", "", "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", Hesap, ""],
        ];

        var sonuclar = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AktarAsync(masa, new(Secilenler), satirlar)));

        sonuclar.Select(s => s[0].Status).Should().BeEquivalentTo([ImportRowStatus.Added, .. Enumerable.Repeat(ImportRowStatus.Existing, 4)]);
        sonuclar.Select(s => s[1].Status).Should().BeEquivalentTo([ImportRowStatus.Completed, .. Enumerable.Repeat(ImportRowStatus.Existing, 4)]);
        (await masa.SayAsync()).Should().Be(2);
        (await TestSunucusu.OkuAsync<int>(masa.Firma.DatabaseName, "SELECT COUNT(*) FROM EmployeeWages")).Should().Be(2);
    }

    [Fact]
    public async Task UcretSutunuVarken_AySecilmedenKaydedilmez_OnizlemeAcilir()
    {
        var masa = await MasaAsync();
        var secim = await masa.TaninanAsync(Liste);

        (await masa.AktarDeneAsync(secim, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await masa.AktarDeneAsync(secim with { Ekler = new() { ["wageFrom"] = "2026-11-15" } }, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await masa.SayAsync()).Should().Be(0);
        var onizleme = await masa.OnizleAsync(secim);
        onizleme.Should().AllSatisfy(s => (s.Status, s.Wage).Should().Be((ImportRowStatus.New, null)));
        onizleme.SelectMany(s => s.Written).Should().NotIntersectWith(
            [ImportField.WorkType, ImportField.Insurance, ImportField.Disability], "seçilmeyen hiçbir şey varsayılmaz");
    }

    /// <summary>Kabul ölçütü: bütün düzeyler açık günlükte numaralar, hesap ve ücret yoktur; yanıtta da kartın numaraları yoktur.</summary>
    [Fact]
    public async Task HesapNumarasiVeUcret_GunlugeDusmez()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var masa = await MasaAsync() with { Uygulama = uygulama };
        var secim = await masa.TaninanAsync(Liste) with { Ekler = new(Secilenler) };

        HttpResponseMessage[] yanitlar =
        [
            await masa.OnizleDeneAsync(secim), await masa.AktarDeneAsync(secim, Guid.NewGuid()), await masa.AktarDeneAsync(secim, Guid.NewGuid()),
            await masa.AktarDeneAsync(secim with { Ekler = [] }, Guid.NewGuid()),
        ];

        yanitlar.Select(y => (int)y.StatusCode).Should().Equal(200, 200, 200, 400);
        var kayitlar = gunluk.Olaylar
            .Select(o => o.RenderMessage(CultureInfo.InvariantCulture) + string.Join(' ', o.Properties.Values) + o.Exception).ToList();
        kayitlar.Should().Contain(y => y.Contains("INSERT INTO [EmployeeWages]") || y.Contains("MERGE [EmployeeWages]"), "günlük gerçekten en ayrıntılı düzeyde");
        kayitlar.Where(y => y.Contains(Hesap) || y.Contains(Tc) || y.Contains("0006100519") || y.Contains("45678") || y.Contains("45.678")).Should().BeEmpty();
        var govdeler = await Task.WhenAll(yanitlar.Select(y => y.Content.ReadAsStringAsync()));
        govdeler.Where(y => y.Contains(Hesap) || y.Contains(Tc) || y.Contains("0006100519")).Should().BeEmpty();
    }

    [Fact]
    public async Task Tamamlama_OkumaSayisiPersonelleArtmaz()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar => ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Information",
            s => s.AddSingleton<ILogEventSink>(gunluk));
        List<int> okumalar = [];
        foreach (var kisi in new[] { 2, 150 })
        {
            var masa = await MasaAsync();
            object?[][] Satirlar(string hesap) => [.. Enumerable.Range(1, kisi).Select(i => new object?[]
                { i, $"Kişi No{i}", "", "", Gun("2025-02-03"), null, "Hayır", 45_000, "N", "Aylık", "", "", hesap, "" })];
            await AktarAsync(masa, new() { ["wageFrom"] = "2026-11-01" }, Satirlar(""));
            gunluk.Olaylar.Clear();

            var sonuc = await AktarAsync(masa with { Uygulama = uygulama }, new(Secilenler), Satirlar(Hesap));

            sonuc.Should().HaveCount(kisi).And.AllSatisfy(s => s.Status.Should().Be(ImportRowStatus.Completed));
            okumalar.Add(gunluk.Olaylar.Count(o => o.RenderMessage(CultureInfo.InvariantCulture).Contains("SELECT [")));
        }

        okumalar[1].Should().Be(okumalar[0]).And.BePositive();
    }

    private WebApplicationFactory<Program> YavasUygulama(Durak durak, string bekleyenKomut) => fikstur.Kimlik.YeniUygulama(
        servisler: s => s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(new KomutuBekleten(durak, bekleyenKomut))));

    private static DateTime Gun(string gun) => Tarih(gun).ToDateTime(default);

    private static byte[] Dosya(params object?[][] satirlar) => DenemeDosyasi.Uret([Basliklar, .. satirlar]);

    private static async Task<IReadOnlyList<ImportRowDto>> AktarAsync(
        AktarimMasasi masa, Dictionary<string, string> ekler, params object?[][] satirlar) =>
        await masa.AktarAsync(await masa.TaninanAsync(Dosya(satirlar)) with { Ekler = ekler });

    private static AktarimMasasi Masa(Kapanislar kapanis) => new(kapanis.Izin.Fikstur, kapanis.Izin.Firma, kapanis.Izin.Token);

    /// <summary>Aktarımın yazabildiği bütün satırlar, sürümleriyle: araya giren her yazma bunu değiştirir.</summary>
    private static async Task<string> HepsiAsync(AktarimMasasi masa) => await TestSunucusu.OkuAsync<string>(masa.Firma.DatabaseName, """
        SELECT CONCAT(
            (SELECT * FROM Employees ORDER BY Id FOR JSON AUTO), (SELECT * FROM EmployeeWages ORDER BY Id FOR JSON AUTO),
            (SELECT * FROM EmployeePayrollStatuses ORDER BY Id FOR JSON AUTO), (SELECT * FROM PastEmployments ORDER BY Id FOR JSON AUTO))
        """);

    private static async Task DogrulaAsync(AktarimMasasi masa, int[] kisiler)
    {
        (await masa.OkuAsync(kisiler[0])).Employee.Should().Be(new EmployeeCard
        {
            FirstName = "Ayşe Nur", LastName = "Yılmaz", NationalId = Tc, InsuranceNumber = Tc, HireDate = Tarih("2024-03-04"), WorkType = WorkType.FullTime,
            BankName = "Örnek Bankası", BankBranch = "0123", Iban = Iban, OccupationCode = "2411.05",
        });
        (await masa.OkuAsync(kisiler[1])).Employee.Should().Be(new EmployeeCard
        {
            FirstName = "Işık", LastName = "Kaya", NationalId = BaskaTc, InsuranceNumber = BaskaTc, HireDate = Tarih("2026-01-05"), WorkType = WorkType.FullTime,
            BankName = "Örnek Bankası", BankBranch = "45", BankAccountNumber = Hesap, OccupationCode = "5223.01",
        });
        (await masa.OkuAsync(kisiler[2])).Employee.Should().Be(new EmployeeCard
        {
            FirstName = "Derya", LastName = "Uz Demir", NationalId = "33333333330", HireDate = Tarih("2025-02-03"), TerminationDate = Tarih("2026-10-15"),
            WorkType = WorkType.FullTime,
        });
        (await masa.UcretlerAsync(kisiler[0])).Should().Equal((Kasim, 45_678.90m, WageBasis.Net));
        (await masa.UcretlerAsync(kisiler[1])).Should().Equal((Kasim, 33_030m, WageBasis.Gross));
        (await masa.UcretlerAsync(kisiler[2])).Should().BeEmpty();
        foreach (var (kisi, ilk) in kisiler.Zip(["2024-03-01", "2026-01-01", "2025-02-01", "2025-02-01"]))
        {
            (await masa.DurumlarAsync(kisi)).Select(d => (d.EffectiveFrom, d.Values)).Should().Equal((Tarih(ilk), Kapanislar.Durum));
        }
    }

    private async Task<AktarimMasasi> MasaAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var token = (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
        return new AktarimMasasi(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token);
    }
}
