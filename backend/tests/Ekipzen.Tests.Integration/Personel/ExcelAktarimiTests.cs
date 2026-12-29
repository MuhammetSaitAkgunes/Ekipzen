using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using Ekipzen.Tests.Unit.Personel.Aktarim;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Personel;

/// <summary>Excel'den toplu ekleme, gerçek SQL Server ve gerçek erişim kapısıyla. Kişiler ve numaralar uydurmadır.</summary>
public sealed class ExcelAktarimiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Tc = "11111111110";
    private const string BaskaTc = "22222222220";
    private const string Iban = "TR330006100519786457841326";

    private static readonly DateTime Giris = new(2026, 1, 5);
    private static readonly DateOnly GirisGunu = new(2026, 1, 5);

    private static readonly byte[] IkiKisi = Dosya(
        ["Ayşe", "Yılmaz", 11111111110d, Giris, Iban],
        ["Işık", "Kaya", null, "05.01.2026", null]);

    /// <summary>
    /// Kabul ölçütü, baştan sona: üstünde firma adı olan bir dosya, kendi başlıklarıyla; bir sütunu kişi
    /// eşler, hatalıyı görür, sağlamları kaydeder ve listede bulur; öteki firmadan göremez.
    /// </summary>
    [Fact]
    public async Task Dosya_EslenirOnizlenirKaydedilir_OtekiFirmadanGorunmez()
    {
        var (a, b) = await IkiFirmaliMasaAsync();
        var kayitli = await a.EkleAsync(new EmployeeCard { FirstName = "Eski", LastName = "Kayıt", NationalId = BaskaTc, HireDate = GirisGunu });
        var dosya = DenemeDosyasi.Uret(k =>
        {
            var sayfa = k.AddWorksheet("Liste");
            sayfa.Cell(1, 1).Value = "Deneme Ltd. Şti. personel listesi";
            DenemeDosyasi.Yaz(
                sayfa,
                3,
                ["Sıra", "ADI SOYADI", "Resmî No", "SGK Giriş", "Net Ücret"],
                [1, "Ayşe Nur Yılmaz", 11111111110d, Giris, 100],
                [2, "Hatalı Kişi", 11111111111d, Giris, 100],
                [3, "Eski Kayıt Demir", BaskaTc, Giris, 100],
                [4, null, null, null, null]);
        });

        var sutunlar = await a.SutunlarAsync(dosya);

        (sutunlar.Sheet, sutunlar.HeaderRow).Should().Be(("Liste", 3));
        sutunlar.Columns.Select(s => (s.Header, s.Field)).Should().Equal(
            ("Sıra", null), ("ADI SOYADI", ImportField.FullName), ("Resmî No", null), ("SGK Giriş", ImportField.HireDate), ("Net Ücret", null));
        sutunlar.Columns[2].Example.Should().Be("…10", "sütunu tanımaya yeter, numarayı göstermez");

        var secim = new Secim(dosya, "Liste", 3, new() { [1] = ImportField.FullName, [2] = ImportField.NationalId, [3] = ImportField.HireDate });
        var onizleme = await a.OnizleAsync(secim);

        onizleme.Select(s => (s.Row, s.Status)).Should().Equal(
            (4, ImportRowStatus.New), (5, ImportRowStatus.Invalid), (6, ImportRowStatus.Existing));
        onizleme[1].Issues.Should().ContainSingle().Which.Field.Should().Be(ImportField.NationalId);
        (onizleme[2].EmployeeId, onizleme[2].Note).Should().Be((kayitli.Id, "Bu TC kimlik numarasıyla kayıtlı: Eski Kayıt."));
        (await a.SayAsync()).Should().Be(1, "önizleme hiçbir şey yazmaz");

        var sonuc = await a.AktarAsync(secim);

        sonuc.Select(s => s.Status).Should().Equal(ImportRowStatus.Added, ImportRowStatus.Invalid, ImportRowStatus.Existing);
        var bulunan = (await a.AraAsync(Tc)).Items.Should().ContainSingle().Subject;
        (bulunan.Id, bulunan.FirstName, bulunan.LastName).Should().Be((sonuc[0].EmployeeId!.Value, "Ayşe Nur", "Yılmaz"));
        (await a.OkuAsync(kayitli.Id)).Should().BeEquivalentTo(kayitli, "zaten kayıtlı karta dokunulmaz");
        (await b.AraAsync(null)).Total.Should().Be(0);
        (await b.OnizleAsync(secim)).Select(s => s.Status).Should().Equal(
            [ImportRowStatus.New, ImportRowStatus.Invalid, ImportRowStatus.New], "öteki firmanın kaydı burada görünmez");
    }

    [Fact]
    public async Task ButunAlanlar_KartaDogruYazilir_FirmaYetkilisiDeAktarir()
    {
        var masa = await MasaAsync();
        string[] basliklar =
        [
            "Ad", "Soyad", "TC", "Doğum Tarihi", "Cinsiyet", "Eğitim Durumu", "Cep Telefonu", "E-mail", "Adres", "Acil Durum Kişisi",
            "Acil Durum Tel", "Giriş Tarihi", "Çıkış Tarihi", "Çıkış Nedeni", "Unvan", "Departman", "Meslek Kodu", "Sözleşme Tipi", "Çalışma Şekli",
            "IBAN No", "Sigorta Durumu", "Kanun No", "Engellilik Derecesi", "Asgari Ücret İstisnası",
        ];
        var dosya = DenemeDosyasi.Uret(
            basliklar,
            ["Ayşe", "Yılmaz", 11111111110d, new DateTime(1990, 5, 17), "K", "Üniversite", 5550000000d, "ayse@ornek.test", "Deneme Mah. No: 2",
                "Ali Yılmaz", "0555 000 00 01", Giris, new DateTime(2026, 11, 30), 3, "Uzman", "Muhasebe", 3313.03, "Belirsiz süreli", "Tam zamanlı", Iban,
                "Emekli", 5510, "2. derece", "Hayır"]);

        var sonuc = await masa.AktarAsync(await masa.TaninanAsync(dosya));

        var numara = sonuc.Single().EmployeeId!.Value;
        (await masa.DurumlarAsync(numara)).Select(d => (d.EffectiveFrom, d.Values)).Should().Equal(
            (new DateOnly(2026, 1, 1), new PayrollStatusValues(InsuranceStatus.SupportPremium, "05510", DisabilityDegree.Second, false)));
        (await masa.OkuAsync(numara)).Employee.Should().Be(new EmployeeCard
        {
            FirstName = "Ayşe",
            LastName = "Yılmaz",
            NationalId = Tc,
            BirthDate = new DateOnly(1990, 5, 17),
            Gender = Domain.Personnel.Gender.Female,
            EducationLevel = Domain.Personnel.EducationLevel.University,
            Phone = "05550000000",
            Email = "ayse@ornek.test",
            Address = "Deneme Mah. No: 2",
            EmergencyContactName = "Ali Yılmaz",
            EmergencyContactPhone = "0555 000 00 01",
            HireDate = GirisGunu,
            TerminationDate = new DateOnly(2026, 11, 30),
            TerminationReason = "03",
            JobTitle = "Uzman",
            Department = "Muhasebe",
            OccupationCode = "3313.03",
            ContractType = Domain.Personnel.ContractType.Indefinite,
            WorkType = Domain.Personnel.WorkType.FullTime,
            Iban = Iban,
        });
    }

    /// <summary>Durum işe giriş ayından başlar; yazılmamışsa kayıt açılmaz, tanınmazsa satır hiç kaydedilmez.</summary>
    [Fact]
    public async Task SigortaDurumu_IseGirisAyindanYazilir_TaninmayanSatiriDurdurur()
    {
        var masa = await MasaAsync();
        var dosya = DenemeDosyasi.Uret(
            ["Ad", "Soyad", "Giriş Tarihi", "Kanun No"],
            ["Eski", "Kişi", new DateTime(1999, 3, 15), "Yok"],
            ["Boş", "Kişi", Giris, null],
            ["Hatalı", "Kişi", Giris, "engelli"]);

        var sonuc = await masa.AktarAsync(await masa.TaninanAsync(dosya));

        sonuc.Select(s => s.Status).Should().Equal(ImportRowStatus.Added, ImportRowStatus.Added, ImportRowStatus.Invalid);
        sonuc[2].Issues.Should().ContainSingle().Which.Field.Should().Be(ImportField.Incentive);
        (await masa.SayAsync()).Should().Be(2);
        (await masa.DurumlarAsync(sonuc[0].EmployeeId!.Value)).Select(d => (d.EffectiveFrom, d.IsCurrent, d.Values!.Incentive))
            .Should().Equal((new DateOnly(2003, 7, 1), true, InsuranceIncentives.None));
        (await masa.DurumlarAsync(sonuc[1].EmployeeId!.Value)).Should().BeEmpty();
    }

    /// <summary>Kabul ölçütü: kayıt yazıldı ama yanıt kişiye ulaşmadı. Numarasız personel de iki kez eklenmez.</summary>
    [Fact]
    public async Task YanitiUlasmayanAktarim_Yinelenince_KimseIkiKezEklenmez()
    {
        var masa = await MasaAsync();
        var secim = await masa.TaninanAsync(IkiKisi);
        await using var kopan = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KaydettiktenSonraKoparan())));
        var gonderim = Guid.NewGuid();

        (await (masa with { Uygulama = kopan }).AktarDeneAsync(secim, gonderim)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await masa.SayAsync()).Should().Be(2, "denemenin anlamı kaydın yazılmış olmasına bağlı");

        var tekrar = await masa.AktarAsync(secim, gonderim);

        tekrar.Should().AllSatisfy(s => s.Status.Should().Be(ImportRowStatus.Added, "kişi eklendiğini görmeli"));
        (await masa.SayAsync()).Should().Be(2);
    }

    /// <summary>Kişi yanıt gelmeyince sayfayı yenileyip baştan başladı: gönderim numarası başkadır.</summary>
    [Fact]
    public async Task AyniDosya_BastanAktarilinca_NumarasizKisiDeKayitliGorunur()
    {
        var masa = await MasaAsync();
        var secim = await masa.TaninanAsync(IkiKisi);
        await masa.AktarAsync(secim);

        var ikinci = await masa.AktarAsync(secim);

        ikinci.Select(s => (s.Status, s.Note)).Should().Equal(
            (ImportRowStatus.Existing, "Bu TC kimlik numarasıyla kayıtlı: Ayşe Yılmaz."),
            (ImportRowStatus.Existing, "Aynı ad ve işe giriş tarihiyle kayıtlı: Işık Kaya."));
        (await masa.SayAsync()).Should().Be(2);
    }

    [Fact]
    public async Task AyniGonderim_AyniAndaGelirse_BirKezYazilir()
    {
        var masa = await MasaAsync();
        var secim = await masa.TaninanAsync(IkiKisi);
        var gonderim = Guid.NewGuid();

        var sonuclar = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => masa.AktarAsync(secim, gonderim)));

        sonuclar.Select(s => string.Join(',', s.Select(r => r.EmployeeId))).Distinct().Should().ContainSingle();
        sonuclar.SelectMany(s => s).Should().AllSatisfy(s => s.Status.Should().Be(ImportRowStatus.Added));
        (await masa.SayAsync()).Should().Be(2);
    }

    /// <summary>Okuma ile yazma arasında aynı kişi elle eklendi: aktarım bunu görür, ötekileri yine de ekler.</summary>
    [Fact]
    public async Task AktarilirkenElleEklenenKisi_KayitliGorunur_OtekilerEklenir()
    {
        var masa = await MasaAsync();
        await masa.EkleAsync(new EmployeeCard { FirstName = "Anahtar", LastName = "İçin", NationalId = BaskaTc, HireDate = GirisGunu });
        var secim = await masa.TaninanAsync(IkiKisi);
        var durak = new Durak();
        await using var yavas = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, "MERGE [Employees]"))));

        var bekleyen = Task.Run(() => (masa with { Uygulama = yavas }).AktarAsync(secim));
        await durak.VarildiAsync();
        var elle = await masa.EkleAsync(new EmployeeCard { FirstName = "Ayşe", LastName = "Yılmaz", NationalId = Tc, HireDate = GirisGunu });
        durak.Birak();

        var sonuc = await bekleyen;
        sonuc.Select(s => s.Status).Should().Equal(ImportRowStatus.Existing, ImportRowStatus.Added);
        sonuc[0].EmployeeId.Should().Be(elle.Id);
        (await masa.SayAsync()).Should().Be(3);
    }

    [Fact]
    public async Task NumarasiEksikAdas_AyniKisiSayilir_NumarasiFarkliysaSayilmaz()
    {
        var masa = await MasaAsync();
        await masa.EkleAsync(new EmployeeCard { FirstName = "Ayşe", LastName = "Yılmaz", HireDate = GirisGunu });
        await masa.EkleAsync(new EmployeeCard { FirstName = "Işık", LastName = "Kaya", NationalId = BaskaTc, HireDate = GirisGunu });
        var dosya = Dosya(
            ["AYŞE", "YILMAZ", Tc, Giris, null],
            ["Ayşe", "Yılmaz", null, new DateTime(2025, 1, 5), null],
            ["Işık", "Kaya", "33333333330", Giris, null]);

        (await masa.OnizleAsync(await masa.TaninanAsync(dosya))).Select(s => s.Status).Should().Equal(
            ImportRowStatus.Existing, ImportRowStatus.New, ImportRowStatus.New);
    }

    /// <summary>
    /// Ayrılmış kişi dosyada yeni bir girişle: aktarım dönem açmaz, ikinci kart da eklemez, kişiyi karta yönlendirir.
    /// </summary>
    [Fact]
    public async Task AyrilipDonenKisi_KartinaDokunulmadanAtlanir_NeYapilacagiSoylenir()
    {
        var masa = await MasaAsync();
        var ayrilis = new DateOnly(2026, 3, 31);
        EmployeeCard ayrilan = new() { FirstName = "Ayşe", LastName = "Yılmaz", NationalId = Tc, HireDate = GirisGunu, TerminationDate = ayrilis };
        var ayse = await masa.EkleAsync(ayrilan);
        await masa.EkleAsync(ayrilan with { FirstName = "Işık", LastName = "Kaya", NationalId = null });
        await masa.EkleAsync(ayrilan with { FirstName = "Derya", LastName = "Uz", NationalId = BaskaTc });
        var donus = new DateTime(2026, 6, 1);
        var secim = await masa.TaninanAsync(Dosya(
            ["Ayşe", "Yılmaz", Tc, donus, null],
            ["IŞIK", "KAYA", "33333333330", donus, null],
            ["Işık", "Kaya", null, new DateTime(2026, 3, 31), null],
            ["Derya", "Uz", "44444444440", donus, null],
            ["Ayşe", "Yılmaz", null, Giris, null]));

        var sonuc = await masa.AktarAsync(secim);

        sonuc.Select(s => (s.Status, s.Note)).Should().Equal(
            (ImportRowStatus.Existing, "Bu TC kimlik numarasıyla kayıtlı: Ayşe Yılmaz (işten ayrılmış). Geri döndüyse kartını açıp yeniden işe alın."),
            (ImportRowStatus.Existing, "Aynı adla kayıtlı: Işık Kaya (işten ayrılmış). Geri döndüyse kartını açıp yeniden işe alın; başka biriyse formdan ekleyin."),
            (ImportRowStatus.Added, null),
            (ImportRowStatus.Added, null),
            (ImportRowStatus.Existing, "Aynı ad ve işe giriş tarihiyle kayıtlı: Ayşe Yılmaz (işten ayrılmış)."));
        (await masa.OkuAsync(ayse.Id)).Should().BeEquivalentTo(ayse, "aktarım karta da dönemlerine de dokunmaz");
    }

    /// <summary>Yeniden işe alınanın giriş günü değişir; eski dosya yine de onu tanımalı, yoksa ikinci kart açılırdı.</summary>
    [Fact]
    public async Task YenidenIseAlinanNumarasizKisi_EskiDosyadaOncekiGirisGununden_Taninir()
    {
        var masa = await MasaAsync();
        var kart = new EmployeeCard { FirstName = "Işık", LastName = "Kaya", HireDate = GirisGunu, TerminationDate = new DateOnly(2026, 3, 31) };
        var isik = await masa.EkleAsync(kart);
        await masa.YenidenIseAlAsync(isik, kart with { HireDate = new DateOnly(2026, 6, 1), TerminationDate = null });

        var sonuc = await masa.AktarAsync(await masa.TaninanAsync(Dosya(["Işık", "Kaya", null, Giris, null])));

        (sonuc.Single().Status, sonuc.Single().EmployeeId).Should().Be((ImportRowStatus.Existing, isik.Id));
        (await masa.SayAsync()).Should().Be(1);
    }

    /// <summary>
    /// Kabul ölçütü: bütün düzeyler açık günlükle, başarılı ve başarısız her adımda numaralar ne günlüğe ne
    /// yanıta düşer.
    /// </summary>
    [Fact]
    public async Task TcVeIban_GunluklereVeYanitlaraDusmez()
    {
        var gunluk = new Gunluk();
        var masa = await MasaAsync();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        masa = masa with { Uygulama = uygulama };
        var dosya = Dosya(
            ["Ayşe", "Yılmaz", Tc, Giris, Iban],
            ["Hatalı", "Kişi", 11111111111d, Giris, Iban[..^1]],
            ["Sayı", "Iban", null, Giris, 3.30006100519786e23]);
        var secim = await masa.TaninanAsync(dosya);

        HttpResponseMessage[] yanitlar =
        [
            await masa.SutunlarDeneAsync(dosya),
            await masa.OnizleDeneAsync(secim),
            await masa.AktarDeneAsync(secim, Guid.NewGuid()),
            await masa.AktarDeneAsync(secim, Guid.NewGuid()),
            await masa.OnizleDeneAsync(secim with { Dosya = dosya[..^200] }),
        ];

        yanitlar.Select(y => (int)y.StatusCode).Should().Equal(200, 200, 200, 200, 400);
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage(CultureInfo.InvariantCulture) + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(yanitlar.Select(y => y.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("[Employees]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Should().Contain(y => y.Contains("Excel dosyası okunamadı"));
        yazilanlar.Where(y => y.Contains("1111111111") || y.Contains("0006100519") || y.Contains("3.30006")).Should().BeEmpty();
    }

    [Fact]
    public async Task DosyaSinirlari_AciklamaylaReddedilir()
    {
        var masa = await MasaAsync();
        var coksatir = Dosya([.. Enumerable.Range(0, ImportLimits.Rows + 1).Select(i => new object?[] { "Kişi", $"No {i}", null, Giris, null })]);

        (await FormHatasiAsync(await masa.SutunlarDeneAsync([]))).Should().Be("Dosya boş ya da gönderilmedi.");
        (await FormHatasiAsync(await masa.SutunlarDeneAsync(new byte[ImportLimits.FileBytes + 1]))).Should().Be("Dosya en çok 5 MB olabilir.");
        (await FormHatasiAsync(await masa.OnizleDeneAsync(await masa.TaninanAsync(coksatir))))
            .Should().Be("Bir seferde en çok 2000 satır aktarılabilir. Dosyayı bölün.");
        (await FormHatasiAsync(await masa.OnizleDeneAsync(await masa.TaninanAsync(Dosya()))))
            .Should().StartWith("Başlık satırının altında");
        (await FormHatasiAsync(await masa.OnizleDeneAsync(await masa.TaninanAsync(IkiKisi) with { Sayfa = "Yok" })))
            .Should().Be("Seçilen sayfa dosyada bulunamadı.");
        var baslikYerineKisi = await masa.SutunlarAsync(DenemeDosyasi.Uret(["Ayşe Yılmaz", Tc], ["Işık Kaya", BaskaTc]));
        baslikYerineKisi.Columns[1].Header.Should().Be("…10", "başlıksız dosyada ilk kişinin numarası açık dönmez");
        (await masa.SutunlarDeneAsync(new byte[ImportLimits.FileBytes + (2 * 1024 * 1024)])).StatusCode.Should().BeOneOf(
            HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge);
    }

    /// <summary>
    /// Kabul ölçütü: dosya sunucuda kalmaz. Çerçeve büyük dosyayı kendiliğinden geçici klasöre yazardı; testlerde o
    /// klasör yoktur (<c>GeciciKlasorYok</c>), yazmaya kalkan istek dosyanın içeriğine gelemez.
    /// </summary>
    [Fact]
    public async Task BuyukDosya_SunucununDiskineYazilmaz()
    {
        var masa = await MasaAsync();

        // Yalnız 400 yetmez, geçici klasör hatası da 400 döner; bu ileti içerik okununca verilir.
        (await FormHatasiAsync(await masa.SutunlarDeneAsync(new byte[ImportLimits.FileBytes]))).Should().StartWith("Dosya okunamadı.");
    }

    [Fact]
    public async Task CelisenEsleme_Reddedilir()
    {
        var masa = await MasaAsync();
        var secim = await masa.TaninanAsync(IkiKisi);

        Dictionary<int, ImportField>[] celisenler =
        [
            [],
            new() { [0] = ImportField.FirstName, [1] = ImportField.FirstName },
            new() { [0] = ImportField.FullName, [1] = ImportField.LastName },
            new() { [-1] = ImportField.FullName },
        ];

        foreach (var esleme in celisenler)
        {
            (await masa.OnizleDeneAsync(secim with { Esleme = esleme })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        (await masa.AktarDeneAsync(secim, Guid.Empty)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await masa.SayAsync()).Should().Be(0);
    }

    /// <summary>En büyük aktarım: tek seferde yazılır ve kişi başına sorgu yapılmaz.</summary>
    [Fact]
    public async Task EnBuyukAktarim_SorguSayisiPersonelleArtmaz()
    {
        var masa = await MasaAsync();
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar => ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Information",
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var dosya = Dosya([.. Enumerable.Range(0, ImportLimits.Rows).Select(i => new object?[] { "Kişi", $"No {i}", UydurmaTc(i), Giris, Iban })]);
        var secim = await masa.TaninanAsync(dosya);

        var sonuc = await (masa with { Uygulama = uygulama }).AktarAsync(secim);

        sonuc.Should().HaveCount(ImportLimits.Rows).And.AllSatisfy(s => s.Status.Should().Be(ImportRowStatus.Added));
        (await masa.SayAsync()).Should().Be(ImportLimits.Rows);
        gunluk.Olaylar.Count(o => o.RenderMessage(CultureInfo.InvariantCulture).Contains("FROM [Employees]"))
            .Should().Be(2, "özet anahtarı ve kayıtlı olanlar birer kez okunur");
    }

    private static byte[] Dosya(params object?[][] satirlar) => DenemeDosyasi.Uret([DenemeDosyasi.Basliklar, .. satirlar]);

    /// <summary>Sağlama kuralına uyan, kimseye ait olması amaçlanmayan numara.</summary>
    private static string UydurmaTc(int sira)
    {
        var h = (100_000_000 + sira).ToString(CultureInfo.InvariantCulture).Select(c => c - '0').ToArray();
        var onuncu = (((h[0] + h[2] + h[4] + h[6] + h[8]) * 7) + ((h[1] + h[3] + h[5] + h[7]) * 9)) % 10;
        return $"{100_000_000 + sira}{onuncu}{(h.Sum() + onuncu) % 10}";
    }

    private static async Task<string> FormHatasiAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Single().Value.Single();
    }

    private async Task<Masa> MasaAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var token = (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
        return new Masa(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token);
    }

    private async Task<(Masa A, Masa B)> IkiFirmaliMasaAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var token = (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
        var a = await fikstur.KuruluFirmaAsync("A Ltd.");
        var b = await fikstur.KuruluFirmaAsync("B Ltd.");
        await fikstur.MusavirYapAsync(a.Id, eposta);
        await fikstur.MusavirYapAsync(b.Id, eposta);
        return (new Masa(fikstur, a, token), new Masa(fikstur, b, token));
    }

    private sealed record Secim(byte[] Dosya, string Sayfa, int BaslikSatiri, Dictionary<int, ImportField> Esleme);

    /// <summary>Bir kişinin bir firmadaki aktarım istekleri.</summary>
    private sealed record Masa(FirmaFiksturu Fikstur, Tenant Firma, string Token)
    {
        public WebApplicationFactory<Program>? Uygulama { get; init; }

        private string Adres => $"/api/firmalar/{Firma.Id}/personel";

        public Task<HttpResponseMessage> SutunlarDeneAsync(byte[] dosya) => GonderAsync("aktarim/sutunlar", Form(dosya));

        public async Task<ImportColumnsDto> SutunlarAsync(byte[] dosya) => await OkuAsync<ImportColumnsDto>(await SutunlarDeneAsync(dosya));

        /// <summary>Kişi hiçbir şeyi değiştirmeden, tanınan sütunlarla.</summary>
        public async Task<Secim> TaninanAsync(byte[] dosya)
        {
            var sutunlar = await SutunlarAsync(dosya);
            return new Secim(dosya, sutunlar.Sheet, sutunlar.HeaderRow, sutunlar.Columns
                .Where(s => s.Field is not null).ToDictionary(s => s.Index, s => s.Field!.Value));
        }

        public Task<HttpResponseMessage> OnizleDeneAsync(Secim secim) => GonderAsync("aktarim/onizleme", Form(secim));

        public async Task<IReadOnlyList<ImportRowDto>> OnizleAsync(Secim secim) =>
            (await OkuAsync<EmployeeImportReport>(await OnizleDeneAsync(secim))).Rows;

        public Task<HttpResponseMessage> AktarDeneAsync(Secim secim, Guid gonderim)
        {
            var form = Form(secim);
            form.Add(new StringContent(gonderim.ToString()), "requestId");
            return GonderAsync("aktarim", form);
        }

        public async Task<IReadOnlyList<ImportRowDto>> AktarAsync(Secim secim, Guid? gonderim = null) =>
            (await OkuAsync<EmployeeImportReport>(await AktarDeneAsync(secim, gonderim ?? Guid.NewGuid()))).Rows;

        public async Task<EmployeeDto> EkleAsync(EmployeeCard kart) => await OkuAsync<EmployeeDto>(await GonderAsync(
            "", JsonContent.Create(new { requestId = Guid.NewGuid(), employee = kart }, options: FirmaFiksturu.Json)));

        public async Task<EmployeeDto> YenidenIseAlAsync(EmployeeDto acilan, EmployeeCard kart) =>
            await OkuAsync<EmployeeDto>(await GonderAsync($"{acilan.Id}/yeniden-ise-al", JsonContent.Create(
                new { requestId = Guid.NewGuid(), version = acilan.Version, employee = kart }, options: FirmaFiksturu.Json)));

        public async Task<EmployeeDto> OkuAsync(int id) => await OkuAsync<EmployeeDto>(await GonderAsync($"{id}", null));

        public async Task<PagedResult<EmployeeListItemDto>> AraAsync(string? aranan) => await OkuAsync<PagedResult<EmployeeListItemDto>>(
            await GonderAsync("ara", JsonContent.Create(new { search = aranan }, options: FirmaFiksturu.Json)));

        public async Task<IReadOnlyList<PayrollStatusDto>> DurumlarAsync(int id) =>
            (await OkuAsync<PayrollStatusesDto>(await GonderAsync($"{id}/sigorta-durumu", null))).Statuses;

        public Task<int> SayAsync() => TestSunucusu.OkuAsync<int>(Firma.DatabaseName, "SELECT COUNT(*) FROM Employees");

        private static MultipartFormDataContent Form(byte[] dosya) => new() { { new ByteArrayContent(dosya), "file", "personel.xlsx" } };

        private static MultipartFormDataContent Form(Secim secim)
        {
            var form = Form(secim.Dosya);
            form.Add(new StringContent(secim.Sayfa), "sheet");
            form.Add(new StringContent($"{secim.BaslikSatiri}"), "headerRow");
            foreach (var (sutun, alan) in secim.Esleme)
            {
                form.Add(new StringContent($"{alan}"), $"columns[{sutun}]");
            }

            return form;
        }

        private static async Task<T> OkuAsync<T>(HttpResponseMessage yanit)
        {
            yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
            return (await yanit.Content.ReadFromJsonAsync<T>(FirmaFiksturu.Json))!;
        }

        private async Task<HttpResponseMessage> GonderAsync(string uc, HttpContent? govde)
        {
            using var istemci = (Uygulama ?? Fikstur.Kimlik.Uygulama).CreateClient();
            using var istek = new HttpRequestMessage(govde is null ? HttpMethod.Get : HttpMethod.Post, $"{Adres}/{uc}".TrimEnd('/'));
            istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            istek.Content = govde;
            return await istemci.SendAsync(istek);
        }
    }
}
