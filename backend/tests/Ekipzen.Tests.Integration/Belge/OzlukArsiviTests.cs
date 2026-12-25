using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Belge;

/// <summary>Özlük arşivi uçları, gerçek SQL Server, gerçek disk ve gerçek erişim kapısıyla. Belgeler uydurmadır.</summary>
public sealed class OzlukArsiviTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Icerik = "%PDF-1.7 uydurma-saglik-raporu";
    private const string DosyaAdi = "Ayşe Yılmaz 11111111110 raporu.pdf";
    private const string Aciklama = "uydurma-aciklama";
    private const string BelgeKaydi = "INSERT INTO [EmployeeDocuments]";

    private static readonly DocumentDetails Rapor = new()
    {
        Type = "health_report", ExpiresOn = new DateOnly(2027, 12, 31), Description = Aciklama,
    };

    private static readonly byte[] Pdf = Encoding.UTF8.GetBytes(Icerik);

    /// <summary>Kabul ölçütü: firma yetkilisi de müşavir de yükler, görür, düzeltir ve indirir.</summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task Belge_YuklenirGorunurDuzeltilirIner(AccessRole rol)
    {
        var dosya = await DosyaAsync(rol);

        var yuklenen = await BelgeAsync(await dosya.YukleAsync(Rapor));

        yuklenen.Document.Should().Be(Rapor);
        (yuklenen.FileName, yuklenen.SizeBytes, yuklenen.Withdrawal).Should().Be((DosyaAdi, Pdf.Length, null));
        yuklenen.UploadedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5));
        (await dosya.ListeleAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(yuklenen);

        var inen = await dosya.IndirAsync(yuklenen.Id);
        (await inen.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);

        var duzeltme = new DocumentDetails { Type = "disability_report", ExpiresOn = null, Description = null };
        var duzelen = await BelgeAsync(await dosya.DuzeltAsync(yuklenen, duzeltme));
        duzelen.Document.Should().Be(duzeltme);
        duzelen.FileName.Should().Be(DosyaAdi);
        (await dosya.ListeleAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(duzelen);
    }

    /// <summary>Kabul ölçütü: indirme her zaman ek olarak ve betik sayılmayan türle yapılır.</summary>
    [Theory]
    [InlineData("rapor.PDF", "%PDF-", "application/pdf")]
    [InlineData("kimlik.jpg", "\u00FF\u00D8\u00FF", "image/jpeg")]
    [InlineData("kimlik.jpeg", "\u00FF\u00D8\u00FF", "image/jpeg")]
    [InlineData("foto.png", "\u0089PNG\r\n\u001A\n", "image/png")]
    [InlineData("sözleşme.docx", "PK\u0003\u0004", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    public async Task Inen_EkOlarakVeSabitTurleGelir(string ad, string basi, string tur)
    {
        var dosya = await OrtakDosyaAsync();
        var icerik = Encoding.Latin1.GetBytes(basi + "<script>alert(1)</script>");

        // Tarayıcının bildirdiği tür kişinin elindedir.
        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor, icerik, ad, bildirilenTur: "text/html"));
        var inen = await dosya.IndirAsync(belge.Id);

        inen.Content.Headers.ContentType!.ToString().Should().Be(tur);
        inen.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        inen.Content.Headers.ContentDisposition.FileNameStar.Should().Be(ad);
        inen.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        inen.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await inen.Content.ReadAsByteArrayAsync()).Should().Equal(icerik);
    }

    /// <summary>
    /// Kabul ölçütü: numara değiştirerek başkasının belgesine ulaşılamaz. Her firmanın numaraları 1'den başladığı
    /// için iki firmada da aynı numaralar vardır.
    /// </summary>
    [Fact]
    public async Task OtekiFirmaninYaDaPersonelinBelgesine_Ulasilamaz()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await DosyaAsync(eposta, token, AccessRole.Advisor);
        var b = await DosyaAsync(eposta, token, AccessRole.Advisor);
        var kisi = await a.BaskaPersonelAsync();
        var belge = await BelgeAsync(await a.YukleAsync(Rapor));
        b.Personel.Should().Be(a.Personel, "denemenin anlamı numaraların aynı olmasına bağlı");

        foreach (var disaridan in new[] { b, kisi })
        {
            (await disaridan.ListeleAsync()).Should().BeEmpty();
            HttpResponseMessage[] denemeler =
            [
                await disaridan.IndirAsync(belge.Id),
                await disaridan.DuzeltAsync(belge, Rapor with { Type = "other" }),
                await disaridan.GeriCekAsync(belge.Id, "neden"),
            ];
            denemeler.Select(d => d.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.NotFound);
        }

        var bBelgesi = await BelgeAsync(await b.YukleAsync(Rapor, "%PDF-1.7 B firmasi"u8.ToArray()));
        bBelgesi.Id.Should().Be(belge.Id);
        (await (await b.IndirAsync(belge.Id)).Content.ReadAsStringAsync()).Should().Contain("B firmasi");

        var yabanci = a with { Token = (await GirisYapmisKisiAsync()).Token };
        (await yabanci.IndirAsync(belge.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await (a with { Personel = 9999 }).YukleAsync(Rapor)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await a.ListeleAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(belge);
    }

    /// <summary>Kabul ölçütü: diskteki dosya düz okunamaz; adı, açıklama ve neden veritabanında da açık durmaz.</summary>
    [Fact]
    public async Task DisktekiDosyaVeKayittakiMetinler_SifreliDurur()
    {
        var dosya = await DosyaAsync();
        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor));
        (await dosya.GeriCekAsync(belge.Id, "uydurma-neden")).EnsureSuccessStatusCode();

        var yol = dosya.Disktekiler().Should().ContainSingle().Which;
        var diskteki = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(yol));
        diskteki.Should().NotContain("uydurma").And.NotContain("%PDF");
        Path.GetFileName(yol).Should().MatchRegex("^[0-9a-f]{32}$");

        var satir = await TestSunucusu.OkuAsync<string>(
            dosya.Firma.DatabaseName, "SELECT (SELECT * FROM EmployeeDocuments FOR XML PATH)");
        satir.Should().Contain("health_report", "sorgu satırın tamamını okumalı");
        satir.Should().NotContain("uydurma").And.NotContain("11111111110").And.NotContain("raporu");
    }

    [Fact]
    public async Task DisktekiDosyalarYerDegistirirse_BaskaBelgeAcilmaz()
    {
        var dosya = await DosyaAsync();
        var ilk = await BelgeAsync(await dosya.YukleAsync(Rapor));
        var ilkYol = dosya.Disktekiler().Single();
        await BelgeAsync(await dosya.YukleAsync(Rapor, "%PDF-1.7 ikinci"u8.ToArray()));

        File.Copy(dosya.Disktekiler().Single(y => y != ilkYol), ilkYol, overwrite: true);

        (await dosya.IndirAsync(ilk.Id)).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    [Theory]
    [InlineData("rapor.exe", Icerik, "PDF, JPG, PNG")]
    [InlineData("rapor.pdf.html", Icerik, "PDF, JPG, PNG")]
    [InlineData("rapor", Icerik, "PDF, JPG, PNG")]
    [InlineData("rapor.pdf", "<html><script>alert(1)</script>", "uzantısıyla uyuşmuyor")]
    [InlineData("foto.png", Icerik, "uzantısıyla uyuşmuyor")]
    [InlineData("kimlik.jpg", "\n\u00FF\u00D8\u00FF", "uzantısıyla uyuşmuyor")]
    [InlineData("rapor.pdf", "", "Dosya boş")]
    public async Task AlinmayanDosya_NedeniyleReddedilir(string ad, string icerik, string mesaj)
    {
        var dosya = await DosyaAsync();

        var yanit = await dosya.YukleAsync(Rapor, Encoding.UTF8.GetBytes(icerik), ad);

        (await HatalarAsync(yanit)).Should().ContainKey("File").WhoseValue.Should().ContainMatch($"*{mesaj}*");
        dosya.Disktekiler().Should().BeEmpty();
        (await dosya.ListeleAsync()).Should().BeEmpty();
    }

    /// <summary>Bazı programlar imzadan önce boş satır ya da UTF-8 işareti yazar; okuyucular bunları açar.</summary>
    [Theory]
    [InlineData("\r\n", 0, true)]
    [InlineData("\uFEFF", 0, true)]
    [InlineData("", 1019, true)]
    [InlineData("", 1020, false)]
    public async Task PdfImzasi_Ilk1024BaytIcindeAranir(string onundeki, int bosluk, bool alinir)
    {
        var dosya = await OrtakDosyaAsync();
        byte[] icerik = [.. Encoding.UTF8.GetBytes(onundeki), .. Enumerable.Repeat((byte)' ', bosluk), .. Pdf];

        var yanit = await dosya.YukleAsync(Rapor, icerik);

        if (alinir)
        {
            var inen = await dosya.IndirAsync((await BelgeAsync(yanit)).Id);
            (await inen.Content.ReadAsByteArrayAsync()).Should().Equal(icerik);
        }
        else
        {
            (await HatalarAsync(yanit))["File"].Should().ContainMatch("*uzantısıyla uyuşmuyor*");
        }
    }

    [Fact]
    public async Task BoyutSiniri_TamSinirKabulEdilir_AsanReddedilir()
    {
        var dosya = await DosyaAsync();
        var icerik = new byte[UploadedFile.MaxBytes + 1];
        Pdf.CopyTo(icerik, 0);

        (await HatalarAsync(await dosya.YukleAsync(Rapor, icerik)))["File"].Should().ContainMatch("*10 MB*");
        dosya.Disktekiler().Should().BeEmpty();

        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor, icerik[..^1]));
        (await (await dosya.IndirAsync(belge.Id)).Content.ReadAsByteArrayAsync()).Should().Equal(icerik[..^1]);
    }

    /// <summary>Kabul ölçütü: kişi verdiği adla yol kuramaz.</summary>
    [Theory]
    [InlineData("../../../disari.pdf", "disari.pdf")]
    [InlineData(@"..\..\disari.pdf", "disari.pdf")]
    [InlineData(@"C:\Users\ayse\Belgeler\rapor.pdf", "rapor.pdf")]
    [InlineData("/etc/rapor.pdf", "rapor.pdf")]
    [InlineData("fdp\u202E.pdf", "fdp.pdf")]
    public async Task DosyaAdi_YolKurmaz_YalnizGosterilir(string ad, string gorunen)
    {
        var dosya = await DosyaAsync();

        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor, ad: ad));

        belge.FileName.Should().Be(gorunen);
        dosya.Disktekiler().Should().ContainSingle();
        Directory.GetFiles(fikstur.Kimlik.BelgeKlasoru, "*disari*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Fact]
    public async Task GecersizBilgi_AlaninAdiylaReddedilir()
    {
        var dosya = await DosyaAsync();
        var bozuk = new DocumentDetails { Type = "olmayan", ExpiresOn = new DateOnly(202, 1, 1), Description = new string('a', 201) };
        string[] alanlar = ["Document.Type", "Document.ExpiresOn", "Document.Description"];

        (await HatalarAsync(await dosya.YukleAsync(bozuk))).Keys.Should().BeEquivalentTo(alanlar);

        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor));
        (await HatalarAsync(await dosya.DuzeltAsync(belge, bozuk))).Keys.Should().BeEquivalentTo(alanlar);
    }

    [Fact]
    public async Task OkunamayanKarakter_DogrulamaHatasidir()
    {
        var dosya = await DosyaAsync();
        var bozuk = Rapor with { Description = "rapor\uFFFE" };

        (await HatalarAsync(await dosya.YukleAsync(bozuk))).Keys.Should().Equal("Document.Description");
        (await HatalarAsync(await dosya.YukleAsync(Rapor, ad: "rapor\uFFFE.pdf"))).Keys.Should().Equal("File");

        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor));
        (await HatalarAsync(await dosya.DuzeltAsync(belge, bozuk))).Keys.Should().Equal("Document.Description");
        (await HatalarAsync(await dosya.GeriCekAsync(belge.Id, "neden\uFFFE"))).Keys.Should().Equal("Reason");
    }

    /// <summary>
    /// Kabul ölçütü: kayıt yazıldı ama yanıtı ulaşmadı. Dosya silinmemeli, yinelenen yükleme ikinci belge açmamalı.
    /// </summary>
    [Fact]
    public async Task KayittanSonraBaglantiKoparsa_YinelenenYukleme_TekBelgeBirakir()
    {
        var dosya = await DosyaAsync();
        await using var kopan = Uygulama(new YazdiktanSonraKoparan(BelgeKaydi));
        var gonderim = Guid.NewGuid();

        (await (dosya with { Uygulama = kopan }).YukleAsync(Rapor, gonderim: gonderim))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await SayAsync(dosya)).Should().Be(1, "denemenin anlamı kaydın yazılmış olmasına bağlı");

        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor, gonderim: gonderim));

        (await dosya.ListeleAsync()).Should().ContainSingle().Which.Id.Should().Be(belge.Id);
        (await (await dosya.IndirAsync(belge.Id)).Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
        dosya.Disktekiler().Should().ContainSingle();
    }

    /// <summary>Sonuç bilinmediği için dosya silinmez; geriye kimsenin ulaşamadığı şifreli bir dosya kalır.</summary>
    [Fact]
    public async Task KayittanOnceBaglantiKoparsa_YarimBelgeGorunmez_YinelenenYuklemeTamamlar()
    {
        var dosya = await DosyaAsync();
        await using var kopan = Uygulama(
            new KomutuDegistiren(BelgeKaydi, "RAISERROR(N'Bağlantı kesildi.', 20, 1) WITH LOG"));
        var gonderim = Guid.NewGuid();

        (await (dosya with { Uygulama = kopan }).YukleAsync(Rapor, gonderim: gonderim))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await dosya.ListeleAsync()).Should().BeEmpty();
        dosya.Disktekiler().Should().ContainSingle();

        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor, gonderim: gonderim));
        (await (await dosya.IndirAsync(belge.Id)).Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
        (await dosya.ListeleAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task KayitReddedilirse_DosyaDaSilinir()
    {
        var dosya = await DosyaAsync();
        await using var bozuk = Uygulama(new KomutuDegistiren(BelgeKaydi, "THROW 50000, N'Kayıt yazılamadı.', 1;"));

        (await (dosya with { Uygulama = bozuk }).YukleAsync(Rapor))
            .StatusCode.Should().Be(HttpStatusCode.InternalServerError);

        (await SayAsync(dosya)).Should().Be(0);
        dosya.Disktekiler().Should().BeEmpty();
    }

    [Fact]
    public async Task DosyaYazilamazsa_KayitDaAcilmaz()
    {
        var dosya = await DosyaAsync();
        Directory.CreateDirectory(fikstur.Kimlik.BelgeKlasoru);
        await File.WriteAllTextAsync(dosya.Klasor, "klasörün yerini tutan dosya");
        var gonderim = Guid.NewGuid();

        (await dosya.YukleAsync(Rapor, gonderim: gonderim)).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await SayAsync(dosya)).Should().Be(0);

        File.Delete(dosya.Klasor);
        await BelgeAsync(await dosya.YukleAsync(Rapor, gonderim: gonderim));
    }

    [Fact]
    public async Task AyniGonderim_AyniAndaGelirse_TekBelgeVeTekDosyaKalir()
    {
        var dosya = await DosyaAsync();
        var gonderim = Guid.NewGuid();

        var belgeler = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            await BelgeAsync(await dosya.YukleAsync(Rapor, gonderim: gonderim))));

        belgeler.Select(b => b.Id).Distinct().Should().ContainSingle();
        (await SayAsync(dosya)).Should().Be(1);
        dosya.Disktekiler().Should().ContainSingle();
    }

    [Fact]
    public async Task AyniGonderim_BaskaIcerikle_Reddedilir()
    {
        var dosya = await DosyaAsync();
        var gonderim = Guid.NewGuid();
        await BelgeAsync(await dosya.YukleAsync(Rapor, gonderim: gonderim));
        var ayniBoyda = (byte[])Pdf.Clone();
        ayniBoyda[^1]++;

        HttpResponseMessage[] denemeler =
        [
            await dosya.YukleAsync(Rapor, ayniBoyda, gonderim: gonderim),
            await dosya.YukleAsync(Rapor with { ExpiresOn = null }, gonderim: gonderim),
            await dosya.YukleAsync(Rapor, ad: "baska.pdf", gonderim: gonderim),
            await (await dosya.BaskaPersonelAsync()).YukleAsync(Rapor, gonderim: gonderim),
        ];

        foreach (var deneme in denemeler)
        {
            (await KodAsync(deneme)).Should().Be((409, "already_submitted"));
        }

        (await SayAsync(dosya)).Should().Be(1);
        dosya.Disktekiler().Should().ContainSingle();
    }

    [Fact]
    public async Task IkiKisininDuzeltmesi_BirbiriniEzmez_TekrarEdenAyniDuzeltmeCakismaSayilmaz()
    {
        var dosya = await DosyaAsync();
        var acilan = await BelgeAsync(await dosya.YukleAsync(Rapor));
        var ilk = Rapor with { ExpiresOn = new DateOnly(2028, 1, 1) };
        await BelgeAsync(await dosya.DuzeltAsync(acilan, ilk));

        (await KodAsync(await dosya.DuzeltAsync(acilan, Rapor with { Description = "öteki" })))
            .Should().Be((409, "record_changed"));
        (await BelgeAsync(await dosya.DuzeltAsync(acilan, ilk))).Document.Should().Be(ilk);
    }

    /// <summary>İki istek de belgeyi aynı sürümde okudu; yazma sırasındaki denetim sonuncuyu durdurmalı.</summary>
    [Fact]
    public async Task DuzeltmeSurerkenGeriCekilirse_DuzeltmeReddedilir()
    {
        var dosya = await DosyaAsync();
        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor));
        var durak = new Durak();
        await using var yavas = Uygulama(new KomutuBekleten(durak, "UPDATE [EmployeeDocuments]"));

        var bekleyen = Task.Run(() => (dosya with { Uygulama = yavas }).DuzeltAsync(belge, Rapor with { Type = "other" }));
        await durak.VarildiAsync();
        (await dosya.GeriCekAsync(belge.Id, "yanlış kişi")).EnsureSuccessStatusCode();
        durak.Birak();

        (await KodAsync(await bekleyen)).Should().Be((409, "record_changed"));
        (await dosya.ListeleAsync()).Should().ContainSingle().Which.Document.Should().Be(Rapor);
    }

    /// <summary>Kabul ölçütü: yanlış yüklenen belge geri çekilir, iz bırakmadan silinmez.</summary>
    [Fact]
    public async Task GeriCekilenBelge_Acilmaz_AmaIziVeDosyasiKalir()
    {
        var dosya = await DosyaAsync();
        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor));
        (await HatalarAsync(await dosya.GeriCekAsync(belge.Id, "  "))).Should().ContainKey("Reason");

        await BelgeAsync(await dosya.GeriCekAsync(belge.Id, " Yanlış  kişinin raporu "));
        var ikinciIstek = await BelgeAsync(await dosya.GeriCekAsync(belge.Id, "başka neden"));

        ikinciIstek.Withdrawal!.Reason.Should().Be("Yanlış kişinin raporu", "ilk neden korunur");
        (await dosya.IndirAsync(belge.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await dosya.DuzeltAsync(ikinciIstek, Rapor with { Type = "other" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await dosya.ListeleAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(ikinciIstek);
        dosya.Disktekiler().Should().ContainSingle();
        (await TestSunucusu.OkuAsync<string>(dosya.Firma.DatabaseName, "SELECT WithdrawnByUserId FROM EmployeeDocuments"))
            .Should().NotBeEmpty();
    }

    [Fact]
    public async Task DiskteKaybolanDosya_AnlasilirBicimdeSoylenir()
    {
        var dosya = await DosyaAsync();
        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor));
        File.Delete(dosya.Disktekiler().Single());

        var yanit = await dosya.IndirAsync(belge.Id);

        yanit.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yanit.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Contain("sunucuda bulunamadı");
        (await dosya.ListeleAsync()).Should().ContainSingle();
    }

    /// <summary>
    /// Bir kaydın şifresi çözülemiyor (eksik anahtar, bozulan satır): ötekiler açılmalı, bozuk olan da sessizce
    /// kaybolmamalı.
    /// </summary>
    [Theory]
    [InlineData("DescriptionProtected")]
    [InlineData("FileNameProtected")]
    [InlineData("WithdrawalReasonProtected")]
    public async Task SifresiCozulemeyenBelge_IsaretliGorunur_OtekilereEngelOlmaz(string sutun)
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<ILogEventSink>(gunluk));
        var dosya = await DosyaAsync() with { Uygulama = uygulama };
        var bozuk = await BelgeAsync(await dosya.YukleAsync(Rapor));
        var saglam = await BelgeAsync(await dosya.YukleAsync(Rapor));
        var cekilen = sutun == "WithdrawalReasonProtected";
        if (cekilen)
        {
            await BelgeAsync(await dosya.GeriCekAsync(bozuk.Id, "neden"));
        }

        await TestSunucusu.CalistirAsync(
            dosya.Firma.DatabaseName, $"UPDATE EmployeeDocuments SET {sutun} = N'bozuk' WHERE Id = {bozuk.Id}");

        var liste = await dosya.ListeleAsync();
        liste.Select(b => (b.Id, b.Unreadable)).Should().Equal((saglam.Id, false), (bozuk.Id, true));
        liste[0].Should().BeEquivalentTo(saglam);
        liste[1].Document.Should().Be(Rapor with { Description = null }, "tür ve son tarih şifreli değildir");
        liste[1].FileName.Should().BeEmpty();
        gunluk.Olaylar.Should().Contain(o => o.Level == LogEventLevel.Error && o.Exception != null
            && o.RenderMessage(null).Contains($"{bozuk.Id} numaralı"));

        // Yenisi yüklenince bozuk kayıt listeden kaldırılabilmeli.
        (await BelgeAsync(await dosya.GeriCekAsync(bozuk.Id, "okunamıyor"))).Withdrawal.Should().NotBeNull();
        (await dosya.IndirAsync(saglam.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Bütün düzeyler açık günlükle, başarılı ve hatalı isteklerde ad, açıklama, neden ve içerik görünmez.</summary>
    [Fact]
    public async Task BelgeAdiVeIcerigi_GunlugeDusmez()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s =>
            {
                s.AddSingleton<ILogEventSink>(gunluk);
                s.ConfigureDbContext<TenantDbContext>(o =>
                    o.AddInterceptors(new KomutuDegistiren("UPDATE [EmployeeDocuments]", "SELECT 1/0")));
            });
        var dosya = await DosyaAsync() with { Uygulama = uygulama };

        var belge = await BelgeAsync(await dosya.YukleAsync(Rapor));
        (await dosya.IndirAsync(belge.Id)).EnsureSuccessStatusCode();
        HttpResponseMessage[] hatalar =
        [
            await dosya.YukleAsync(Rapor, "uydurma-icerik"u8.ToArray()),
            await dosya.DuzeltAsync(belge, Rapor with { Description = "uydurma-duzeltme" }),
            await dosya.GeriCekAsync(belge.Id, "uydurma-neden"),
        ];

        hatalar.Select(h => (int)h.StatusCode).Should().Equal(400, 500, 500);
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains(BelgeKaydi), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => y.Contains("uydurma") || y.Contains("11111111110") || y.Contains("raporu")).Should().BeEmpty();
    }

    [Fact]
    public async Task BelgeTurleri_KategorileriyleGelir()
    {
        var dosya = await OrtakDosyaAsync();

        var kategoriler = await (await dosya.TurleriOkuAsync())
            .Content.ReadFromJsonAsync<List<DocumentCategory>>(FirmaFiksturu.Json);

        kategoriler.Should().BeEquivalentTo(DocumentCatalog.Categories, o => o.WithStrictOrdering());
    }

    private WebApplicationFactory<Program> Uygulama(Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor araya) =>
        fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(araya)));

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    private async Task<OzlukDosyasi> DosyaAsync(AccessRole rol = AccessRole.CompanyAdmin)
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        return await DosyaAsync(eposta, token, rol);
    }

    private async Task<OzlukDosyasi> DosyaAsync(string eposta, string token, AccessRole rol)
    {
        var firma = await fikstur.KuruluFirmaAsync(eposta: rol == AccessRole.CompanyAdmin ? eposta : null);
        if (rol == AccessRole.Advisor)
        {
            await fikstur.MusavirYapAsync(firma.Id, eposta);
        }

        return await new OzlukDosyasi(fikstur, firma, token, 0).BaskaPersonelAsync();
    }

    private static OzlukDosyasi? _ortak;

    /// <summary>Yalnız kendi yüklediğine bakan denemeler için; her satıra firma kurmak pahalı.</summary>
    private async Task<OzlukDosyasi> OrtakDosyaAsync() => _ortak ??= await DosyaAsync();

    private static async Task<EmployeeDocumentDto> BelgeAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<EmployeeDocumentDto>(FirmaFiksturu.Json))!;
    }

    private static async Task<IDictionary<string, string[]>> HatalarAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>())!.Errors;
    }

    private static async Task<(int, string?)> KodAsync(HttpResponseMessage yanit) =>
        ((int)yanit.StatusCode, (await yanit.Content.ReadFromJsonAsync<Sorun>())!.Code);

    private static Task<int> SayAsync(OzlukDosyasi dosya) =>
        TestSunucusu.OkuAsync<int>(dosya.Firma.DatabaseName, "SELECT COUNT(*) FROM EmployeeDocuments");

    private sealed record Sorun(string? Code);

    /// <summary>Bir kişinin bir personelin özlük dosyasındaki istekleri.</summary>
    private sealed record OzlukDosyasi(FirmaFiksturu Fikstur, Tenant Firma, string Token, int Personel)
    {
        public WebApplicationFactory<Program>? Uygulama { get; init; }

        public string Klasor => Path.Combine(Fikstur.Kimlik.BelgeKlasoru, $"{Firma.Id}");

        private string Adres => $"/api/firmalar/{Firma.Id}/personel/{Personel}/belgeler";

        public string[] Disktekiler() => Directory.Exists(Klasor) ? Directory.GetFiles(Klasor) : [];

        public async Task<OzlukDosyasi> BaskaPersonelAsync()
        {
            var kart = new EmployeeCard { FirstName = "Uydurma", LastName = "Kişi", HireDate = new DateOnly(2026, 1, 5) };
            var yanit = await GonderAsync(HttpMethod.Post, $"/api/firmalar/{Firma.Id}/personel",
                JsonContent.Create(new { requestId = Guid.NewGuid(), employee = kart }, options: FirmaFiksturu.Json));
            yanit.EnsureSuccessStatusCode();
            return this with { Personel = (await yanit.Content.ReadFromJsonAsync<EmployeeDto>(FirmaFiksturu.Json))!.Id };
        }

        public Task<HttpResponseMessage> YukleAsync(
            DocumentDetails bilgi,
            byte[]? icerik = null,
            string ad = DosyaAdi,
            Guid? gonderim = null,
            string bildirilenTur = "application/pdf")
        {
            var dosya = new ByteArrayContent(icerik ?? Pdf);
            dosya.Headers.ContentType = new MediaTypeHeaderValue(bildirilenTur);
            var form = new MultipartFormDataContent
            {
                { new StringContent($"{gonderim ?? Guid.NewGuid()}"), "requestId" },
                { new StringContent(bilgi.Type!), "type" },
                { new StringContent($"{bilgi.ExpiresOn:yyyy-MM-dd}"), "expiresOn" },
                { new StringContent(bilgi.Description ?? string.Empty), "description" },
            };

            // Tarayıcı adı olduğu gibi yazar; .NET istemcisi ise kendisi kaçışlar.
            dosya.Headers.TryAddWithoutValidation(
                "Content-Disposition", $"form-data; name=\"file\"; filename*=UTF-8''{Uri.EscapeDataString(ad)}");
            form.Add(dosya);
            return GonderAsync(HttpMethod.Post, Adres, form);
        }

        public async Task<List<EmployeeDocumentDto>> ListeleAsync()
        {
            var yanit = await GonderAsync(HttpMethod.Get, Adres);
            yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
            return (await yanit.Content.ReadFromJsonAsync<List<EmployeeDocumentDto>>(FirmaFiksturu.Json))!;
        }

        public Task<HttpResponseMessage> DuzeltAsync(EmployeeDocumentDto acilan, DocumentDetails bilgi) =>
            GonderAsync(HttpMethod.Put, $"{Adres}/{acilan.Id}", JsonContent.Create(
                new { version = acilan.Version, document = bilgi }, options: FirmaFiksturu.Json));

        public Task<HttpResponseMessage> GeriCekAsync(int belge, string neden) =>
            GonderAsync(HttpMethod.Post, $"{Adres}/{belge}/geri-cek", JsonContent.Create(new { reason = neden }));

        public Task<HttpResponseMessage> IndirAsync(int belge) => GonderAsync(HttpMethod.Get, $"{Adres}/{belge}/dosya");

        public Task<HttpResponseMessage> TurleriOkuAsync() =>
            GonderAsync(HttpMethod.Get, $"/api/firmalar/{Firma.Id}/belge-turleri");

        private async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string adres, HttpContent? govde = null)
        {
            using var istemci = (Uygulama ?? Fikstur.Kimlik.Uygulama).CreateClient();
            using var istek = new HttpRequestMessage(yontem, adres) { Content = govde };
            istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            return await istemci.SendAsync(istek);
        }
    }
}
