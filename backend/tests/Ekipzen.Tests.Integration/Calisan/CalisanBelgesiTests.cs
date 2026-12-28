using System.Net;
using System.Text;
using System.Text.Json;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Documents;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Calisan;

/// <summary>Çalışanın belge göndermesi, firmanın kabulü ve reddi; gerçek disk ve gerçek SQL Server.</summary>
public sealed class CalisanBelgesiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private static readonly DocumentDetails Rapor = new() { Type = "health_report", ExpiresOn = new DateOnly(2027, 12, 31) };

    /// <summary>
    /// Kabul ölçütü: gönderilen belge firmanın ekranına düşer; kabul edilene kadar arşivde yoktur ve eksik listesini
    /// kapatmaz. Kabulde firma türü ve tarihi düzeltebilir.
    /// </summary>
    [Fact]
    public async Task GonderilenBelge_KabulEdilinceArsiveGirer()
    {
        var (yetkili, calisan) = await KurAsync();
        var eksikler = await EksiklerAsync(yetkili);
        eksikler.Should().Contain("health_report");

        var gonderilen = await calisan.GonderAsync("other_health");

        gonderilen.Status.Should().Be(DocumentSubmissionStatus.Pending);
        var gelen = (await yetkili.GelenlerAsync()).Should().ContainSingle().Which;
        (gelen.EmployeeId, gelen.FirstName, gelen.Submission.FileName).Should().Be((calisan.Personel, "Ayşe", Kisi.DosyaAdi));
        (await yetkili.ArsivAsync(calisan.Personel)).Should().BeEmpty();
        (await EksiklerAsync(yetkili)).Should().Equal(eksikler);

        var kabul = await yetkili.KabulAsync(calisan.Personel, gonderilen.Id, Rapor);

        kabul.StatusCode.Should().Be(HttpStatusCode.OK);
        (await yetkili.GelenlerAsync()).Should().BeEmpty();
        var arsivdeki = (await yetkili.ArsivAsync(calisan.Personel)).Should().ContainSingle().Which;
        arsivdeki.Document.Should().Be(Rapor);
        (await (await yetkili.GetirAsync($"personel/{calisan.Personel}/belgeler/{arsivdeki.Id}/dosya"))
            .Content.ReadAsByteArrayAsync()).Should().Equal(Kisi.Pdf);
        (await EksiklerAsync(yetkili)).Should().NotContain("health_report");

        var kendisinde = await calisan.BelgelerAsync();
        kendisinde.Submissions.Should().ContainSingle().Which.Status.Should().Be(DocumentSubmissionStatus.Accepted);
        kendisinde.OnFile.Should().BeEmpty("gönderdiği belge iki kez görünmez");
    }

    [Fact]
    public async Task KabulEdilmeyenBelge_NedeniyleCalisanaDoner_ArsiveGirmez()
    {
        var (yetkili, calisan) = await KurAsync();
        var gonderilen = await calisan.GonderAsync();
        (await yetkili.ReddetAsync(calisan.Personel, gonderilen.Id, " ")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest, "nedensiz ret kişiye ne yapacağını söylemez");

        (await yetkili.ReddetAsync(calisan.Personel, gonderilen.Id, "Fotoğraf okunmuyor.")).EnsureSuccessStatusCode();

        var donen = (await calisan.BelgelerAsync()).Submissions.Should().ContainSingle().Which;
        (donen.Status, donen.Message).Should().Be((DocumentSubmissionStatus.Rejected, "Fotoğraf okunmuyor."));
        (await yetkili.ArsivAsync(calisan.Personel)).Should().BeEmpty();
        (await yetkili.GelenlerAsync()).Should().BeEmpty();
        (await yetkili.KabulAsync(calisan.Personel, gonderilen.Id, Rapor)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    /// <summary>Yanlışlıkla gönderilen özel bir fotoğraf olabilir: geri alınınca dosyası da silinir, firma hiç göremez.</summary>
    [Fact]
    public async Task GeriAlinanBelgeninDosyasiSilinir_KabulEdilenGeriAlinamaz()
    {
        var (yetkili, calisan) = await KurAsync();
        var yanlis = await calisan.GonderAsync();
        Disktekiler(yetkili).Should().ContainSingle();

        (await calisan.PostaAsync($"ben/belgeler/{yanlis.Id}/geri-al")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await calisan.PostaAsync($"ben/belgeler/{yanlis.Id}/geri-al")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        Disktekiler(yetkili).Should().BeEmpty();
        (await calisan.BelgelerAsync()).Submissions.Should().BeEmpty();
        (await yetkili.GelenlerAsync()).Should().BeEmpty();
        (await yetkili.GetirAsync($"personel/{calisan.Personel}/gelen-belgeler/{yanlis.Id}/dosya"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yetkili.KabulAsync(calisan.Personel, yanlis.Id, Rapor)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var kabul = await calisan.GonderAsync();
        (await yetkili.KabulAsync(calisan.Personel, kabul.Id, Rapor)).EnsureSuccessStatusCode();
        (await calisan.PostaAsync($"ben/belgeler/{kabul.Id}/geri-al")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        Disktekiler(yetkili).Should().ContainSingle("arşivdeki belgenin dosyası silinmez");
    }

    /// <summary>Geri çekilen belge hangi adresten istenirse istensin aynı yanıtı alır; gönderinin kaydı listede kalır.</summary>
    [Fact]
    public async Task GeriCekilenBelge_HicbirAdrestenAcilmaz()
    {
        var (yetkili, calisan) = await KurAsync();
        var gonderilen = await calisan.GonderAsync();
        var kabul = await Kisi.OkuAsync<DocumentSubmissionDto>(await yetkili.KabulAsync(calisan.Personel, gonderilen.Id, Rapor));
        var adresler = new (Kisi Kisi, string Yol)[]
        {
            (yetkili, $"personel/{calisan.Personel}/belgeler/{kabul.DocumentId}/dosya"),
            (yetkili, $"personel/{calisan.Personel}/gelen-belgeler/{gonderilen.Id}/dosya"),
            (calisan, $"ben/belgeler/{gonderilen.Id}/dosya"),
        };
        foreach (var (kisi, yol) in adresler)
        {
            (await kisi.GetirAsync(yol)).StatusCode.Should().Be(HttpStatusCode.OK, yol);
        }

        (await yetkili.PostaAsync($"personel/{calisan.Personel}/belgeler/{kabul.DocumentId}/geri-cek", new { reason = "yanlış kişi" }))
            .EnsureSuccessStatusCode();

        foreach (var (kisi, yol) in adresler)
        {
            var yanit = await kisi.GetirAsync(yol);
            yanit.StatusCode.Should().Be(HttpStatusCode.NotFound, yol);
            (await Kisi.SorunAsync(yanit)).Title.Should().Be("Bu belge geri çekilmiş.");
        }

        (await calisan.BelgelerAsync()).Submissions.Should().ContainSingle();
        (await TestSunucusu.OkuAsync<int>(yetkili.Firma.DatabaseName, "SELECT COUNT(*) FROM DocumentOpenings"))
            .Should().Be(adresler.Length, "geri çekildikten sonra kimseye verilmedi");
    }

    /// <summary>
    /// Kabul ölçütü: icra yazısı, ücret yazan belge, tutanak ve karışık türler çalışana görünmez, varlığı da söylenmez.
    /// Geri çekilen belge de görünmez.
    /// </summary>
    [Fact]
    public async Task FirmaninIcBelgeleri_CalisanaGorunmezVeInmez()
    {
        var (yetkili, calisan) = await KurAsync();
        var acik = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry", "firmaya-ozel-aciklama");
        var geriCekilen = await yetkili.ArsiveEkleAsync(calisan.Personel, "sgk_entry");
        (await yetkili.PostaAsync($"personel/{calisan.Personel}/belgeler/{geriCekilen.Id}/geri-cek", new { reason = "yanlış" }))
            .EnsureSuccessStatusCode();
        var kapalilar = new List<int> { geriCekilen.Id };
        foreach (var tur in DocumentCatalog.Categories.SelectMany(k => k.Types).Where(t => !t.EmployeeCanView))
        {
            kapalilar.Add((await yetkili.ArsiveEkleAsync(calisan.Personel, tur.Code)).Id);
        }

        var ham = await (await calisan.GetirAsync("ben/belgeler")).Content.ReadAsStringAsync();

        using var json = JsonDocument.Parse(ham);
        var gorunen = json.RootElement.GetProperty("onFile").EnumerateArray().Should().ContainSingle().Which;
        gorunen.EnumerateObject().Select(o => o.Name).Should().BeEquivalentTo("id", "type", "expiresOn", "filedAtUtc");
        gorunen.GetProperty("id").GetInt32().Should().Be(acik.Id);
        ham.Should().NotContain("firmaya-ozel").And.NotContain("raporu");
        foreach (var kapali in kapalilar)
        {
            (await calisan.GetirAsync($"ben/dosyam/{kapali}/dosya")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var inen = await calisan.GetirAsync($"ben/dosyam/{acik.Id}/dosya");
        inen.StatusCode.Should().Be(HttpStatusCode.OK);
        inen.Content.Headers.ContentDisposition!.FileNameStar.Should().Be("SGK işe giriş bildirgesi.pdf", "firmanın verdiği ad kendi notudur");
    }

    [Theory]
    [InlineData("wage_attachment")]
    [InlineData("employment_contract")]
    [InlineData("sgk_entry")]
    [InlineData("uydurma-tur")]
    public async Task FirmaninEkledigiTur_Gonderilemez(string tur)
    {
        var (yetkili, calisan) = await KurAsync();

        (await calisan.GonderDeneAsync(tur)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await yetkili.GelenlerAsync()).Should().BeEmpty();
        Disktekiler(yetkili).Should().BeEmpty();
    }

    [Fact]
    public async Task BelgeTurleri_YalnizCalisanaAcikOlanlariSoyler()
    {
        var (_, calisan) = await KurAsync();

        var ham = await (await calisan.GetirAsync("ben/belge-turleri")).Content.ReadAsStringAsync();

        ham.Should().Contain("health_report").And.NotContain("wage").And.NotContain("İcra").And.NotContain("warning");
    }

    /// <summary>Çalışanın gönderdiği dosyaya firmanınkiyle aynı kurallar uygulanır.</summary>
    [Fact]
    public async Task IcerigiAdinaUymayanYaDaTaninmayanDosya_Reddedilir()
    {
        var (_, calisan) = await KurAsync();

        (await calisan.GonderDeneAsync(icerik: "<script>"u8.ToArray())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await calisan.GonderDeneAsync(ad: "sayfa.html")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await calisan.GonderDeneAsync(icerik: [])).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Telefonun bağlantısı kopunca yinelenen gönderim ikinci belge açmaz; başkasının numarası da çakışmayı söylemez.</summary>
    [Fact]
    public async Task AyniGonderim_IkinciBelgeAcmaz()
    {
        var (yetkili, calisan) = await KurAsync();
        var can = await yetkili.CalisanAsync(await yetkili.PersonelEkleAsync("Can"));
        var gonderim = Guid.NewGuid();

        var ilk = await Kisi.OkuAsync<MySubmissionDto>(await calisan.GonderDeneAsync(gonderim: gonderim));
        var ikinci = await Kisi.OkuAsync<MySubmissionDto>(await calisan.GonderDeneAsync(gonderim: gonderim));
        var baskaIcerik = await calisan.GonderDeneAsync(icerik: "%PDF-1.7 baska"u8.ToArray(), gonderim: gonderim);
        var baskasi = await can.GonderDeneAsync(gonderim: gonderim);

        ikinci.Id.Should().Be(ilk.Id);
        baskaIcerik.StatusCode.Should().Be(HttpStatusCode.Conflict);
        baskasi.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await yetkili.GelenlerAsync()).Should().ContainSingle();
        Disktekiler(yetkili).Should().ContainSingle("reddedilen gönderimin dosyası kalmaz");
    }

    [Fact]
    public async Task BekleyenBelgeSiniri_DiskinDoldurulmasiniOnler()
    {
        var (yetkili, calisan) = await KurAsync();
        for (var i = 0; i < 20; i++)
        {
            await calisan.GonderAsync();
        }

        (await calisan.GonderDeneAsync()).StatusCode.Should().Be(HttpStatusCode.Conflict);
        Disktekiler(yetkili).Should().HaveCount(20);

        var ilk = (await yetkili.GelenlerAsync())[0];
        (await yetkili.KabulAsync(calisan.Personel, ilk.Submission.Id, Rapor)).EnsureSuccessStatusCode();
        (await calisan.GonderDeneAsync()).StatusCode.Should().Be(HttpStatusCode.OK, "sonuçlanan yer açar");
    }

    /// <summary>Yanıtı ulaşmayan kabul yinelenince ikinci arşiv kaydı açılmaz.</summary>
    [Fact]
    public async Task KabulYinelenince_TekArsivKaydiOlur()
    {
        var (yetkili, calisan) = await KurAsync();
        var gonderilen = await calisan.GonderAsync();

        var yanitlar = await Task.WhenAll(
            yetkili.KabulAsync(calisan.Personel, gonderilen.Id, Rapor),
            yetkili.KabulAsync(calisan.Personel, gonderilen.Id, Rapor));

        yanitlar.Select(y => y.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.OK);
        (await yetkili.KabulAsync(calisan.Personel, gonderilen.Id, Rapor with { Type = "other" }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict, "başka bilgiyle gelen kabul yineleme değildir");
        (await yetkili.ArsivAsync(calisan.Personel)).Should().ContainSingle();
    }

    [Fact]
    public async Task KabulIleGeriAlma_AyniAndaGelirse_BiriOlur()
    {
        var (yetkili, calisan) = await KurAsync();
        var gonderilen = await calisan.GonderAsync();

        var yanitlar = await Task.WhenAll(
            yetkili.KabulAsync(calisan.Personel, gonderilen.Id, Rapor),
            calisan.PostaAsync($"ben/belgeler/{gonderilen.Id}/geri-al"));

        yanitlar.Count(y => y.IsSuccessStatusCode).Should().Be(1);
        (await yetkili.ArsivAsync(calisan.Personel)).Count.Should().Be(Disktekiler(yetkili).Length, "dosyasız belge kalmaz");
    }

    [Fact]
    public async Task Musavir_GelenBelgeyeBakarVeKararVerir()
    {
        var (yetkili, calisan) = await KurAsync();
        var musavir = await yetkili.MusavirAsync();
        var gonderilen = await calisan.GonderAsync();

        var inen = await musavir.GetirAsync($"personel/{calisan.Personel}/gelen-belgeler/{gonderilen.Id}/dosya");
        (await inen.Content.ReadAsByteArrayAsync()).Should().Equal(Kisi.Pdf);
        inen.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        (await musavir.KabulAsync(calisan.Personel, gonderilen.Id, Rapor)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Dosya, adı, açıklama ve ret nedeni şifreli durur; en ayrıntılı günlükte de geçmez.</summary>
    [Fact]
    public async Task KisiselMetinler_SifreliDurur_GunlugeYazilmaz()
    {
        var gunluk = new Gunluk();
        await using var uygulama = AyrintiliGunluklu(gunluk);
        var (yetkili, calisan) = await KurAsync();
        (yetkili, calisan) = (yetkili with { Uygulama = uygulama }, calisan with { Uygulama = uygulama });

        var gonderilen = await Kisi.OkuAsync<MySubmissionDto>(await calisan.GonderDeneAsync(aciklama: "uydurma-aciklama"));
        await calisan.BelgelerAsync();
        (await calisan.GetirAsync($"ben/belgeler/{gonderilen.Id}/dosya")).EnsureSuccessStatusCode();
        (await yetkili.ReddetAsync(calisan.Personel, gonderilen.Id, "uydurma-neden")).EnsureSuccessStatusCode();
        (await calisan.IzinIsteDeneAsync("2027-03-01", "2027-03-02", not: "uydurma-izin-notu")).Dispose();

        var satir = await TestSunucusu.OkuAsync<string>(
            yetkili.Firma.DatabaseName, "SELECT (SELECT * FROM DocumentSubmissions FOR XML PATH)");
        var disk = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(Disktekiler(yetkili).Single()));
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception).ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [DocumentSubmissions]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Append(satir).Append(disk)
            .Where(y => y.Contains("uydurma") || y.Contains("11111111110") || y.Contains("raporu")).Should().BeEmpty();
    }

    private WebApplicationFactory<Program> AyrintiliGunluklu(Gunluk gunluk) => fikstur.Kimlik.YeniUygulama(
        ayarlar =>
        {
            ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
            ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
            ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
        },
        s => s.AddSingleton<ILogEventSink>(gunluk));

    private async Task<(FirmaTarafi Yetkili, CalisanKisi Calisan)> KurAsync()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        return (yetkili, await yetkili.CalisanAsync());
    }

    private string[] Disktekiler(FirmaTarafi firma)
    {
        var klasor = Path.Combine(fikstur.Kimlik.BelgeKlasoru, $"{firma.Firma.Id}");
        return Directory.Exists(klasor) ? Directory.GetFiles(klasor) : [];
    }

    private static async Task<IReadOnlyList<string>> EksiklerAsync(FirmaTarafi firma) =>
        (await firma.OkuAsync<CompanyGapsDto>("eksik-belgeler")).Employees.Single().Missing;
}
