using System.Net;
using System.Text.RegularExpressions;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Saklama;

/// <summary>Süresi dolan belgenin kalıcı olarak silinmesi: disk, veritabanı, kaydı ve silinenin başka yerlerdeki izi.</summary>
public sealed partial class BelgeSilmeTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    /// <summary>Kabul ölçütü: dosya diskten, okunan her şey veritabanından gider; belge hiçbir yerden açılmaz, kaydı kalır.</summary>
    [Fact]
    public async Task Silinen_DisktenVeVeritabanindanGider_KaydiKalir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var personel = await firma.AyrilanAsync(ad: "Ayşe", turler: ["photo", "sgk_entry"]);
        var belgeler = await firma.DolanlarAsync(personel);
        var sifreliler = Sifreli().Matches(await firma.TablolarAsync()).Select(m => m.Value).ToList();
        sifreliler.Should().HaveCount(4, "iki belgenin adı ve açıklaması");
        firma.Dosyalar().Should().HaveCount(2);

        (await firma.SilAsync(personel, belgeler[0])).Should().Be(0);

        firma.Dosyalar().Should().Equal(await firma.DosyaYoluAsync(belgeler[1].Id));
        var kalan = await firma.TablolarAsync();
        sifreliler.Count(kalan.Contains).Should().Be(2, "yalnız silinmeyen belgeninkiler durur");
        (await firma.DosyaAsync(personel, belgeler[0].Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firma.GeriCekAsync(personel, belgeler[0].Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firma.Yetkili.ArsivAsync(personel)).Select(b => b.Id).Should().Equal(belgeler[1].Id);
        (await firma.DolanlarAsync(personel)).Select(b => b.Id).Should().Equal(belgeler[1].Id);

        var kayit = (await firma.SilinenlerAsync()).Items.Should().ContainSingle().Which;
        (kayit.EmployeeId, kayit.FirstName, kayit.LastName, kayit.Type, kayit.IsSubmission).Should().Be((personel, "Ayşe", "Yılmaz", "photo", false));
        (kayit.ApprovedByName, kayit.ApprovedByEmail, kayit.KeptUntil).Should().Be(("Ayşe Yılmaz", firma.Yetkili.Eposta, new DateOnly(2010, 6, 30)));
        kayit.ApprovedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        kayit.FileRemovedAtUtc.Should().NotBeNull();
        (await firma.SilinenlerAsync("?unfinished=true")).Items.Should().BeEmpty();
        (await TestSunucusu.OkuAsync<string>(firma.Veritabani, "SELECT (SELECT * FROM DocumentErasures FOR XML PATH)"))
            .Should().NotContain("raporu").And.NotContain("Yılmaz.pdf").And.NotContain("uydurma");
    }

    /// <summary>Kabul ölçütü: geri gelmeyeceği uyarısı ayrıca onaylanmadan hiçbir şey silinmez.</summary>
    [Fact]
    public async Task IkinciOnayYoksa_Silinmez()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var personel = await firma.AyrilanAsync(turler: "photo");
        var belgeler = await firma.DolanlarAsync(personel);
        var adres = $"personel/{personel}/saklama-suresi/sil";

        (await firma.Yetkili.PostaAsync(adres, Saklamalar.Istek(belgeler, onay: false))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await firma.Yetkili.PostaAsync(adres, Saklamalar.Istek([]))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await firma.Yetkili.PostaAsync(adres, new { confirmedPermanent = true })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await firma.DolanlarAsync(personel)).Should().HaveCount(1);
        firma.Dosyalar().Should().HaveCount(1);
    }

    /// <summary>
    /// Kabul ölçütü: çalışanın ve süresi dolmamış olanın belgesi, istek elle yazılsa da silinmez. Seçilenlerden biri uygun
    /// değilse ötekiler de durur.
    /// </summary>
    [Fact]
    public async Task CalisaninVeSuresiDolmayanin_BelgesiSilinmez()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var bugun = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var calisan = await firma.Yetkili.CalisanAsync(await firma.Yetkili.PersonelEkleAsync("Çalışan", Saklamalar.Giris));
        await firma.Yetkili.ArsiveEkleAsync(calisan.Personel, "photo");
        var gonderi = await calisan.GonderAsync("photo");
        var bugunDoluyor = await firma.AyrilanAsync(bugun.AddYears(-5), "Bugün", "photo");
        var karisik = await firma.AyrilanAsync(bugun.AddYears(-6), "Karışık", "photo", "sgk_entry");
        var donen = await firma.AyrilanAsync(ad: "Dönen", turler: "photo");
        var gorulen = await firma.DolanlarAsync(donen);
        await firma.Yetkili.YenidenIseAlAsync(donen, new DateOnly(2020, 1, 6));

        foreach (var personel in new[] { calisan.Personel, bugunDoluyor, karisik })
        {
            await Saklamalar.ReddedilirAsync(await firma.SilDeneAsync(personel, [.. await ArsivdenAsync(personel)]), "retention_not_over");
        }

        await Saklamalar.ReddedilirAsync(await firma.SilDeneAsync(donen, [.. gorulen]), "retention_not_over");
        await Saklamalar.ReddedilirAsync(await firma.SilDeneAsync(calisan.Personel, Gonderi(gonderi.Id)), "retention_not_over");

        // Kişi listeye bakarken süre uzatıldı: görülen liste değil, silme anındaki süre geçerlidir.
        var gorulenKarisik = await firma.DolanlarAsync(karisik);
        gorulenKarisik.Should().ContainSingle();
        await firma.SureYazAsync(7);
        await Saklamalar.ReddedilirAsync(await firma.SilDeneAsync(karisik, [.. gorulenKarisik]), "retention_not_over");

        firma.Dosyalar().Should().HaveCount(6);
        (await firma.SayAsync("DocumentErasures")).Should().Be(0);
        (await firma.DosyaAsync(karisik, (await ArsivdenAsync(karisik))[0].Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        async Task<List<ExpiredDocumentDto>> ArsivdenAsync(int personel) => (await firma.Yetkili.ArsivAsync(personel))
            .ConvertAll(b => new ExpiredDocumentDto(b.Id, default, b.Version, b.Document.Type!, null, default, default, false));
    }

    /// <summary>Kabul ölçütü: belge yalnız bu uçtan silinir. Yeni bir silme ucu bu testi kırar.</summary>
    [Fact]
    public void BelgeyiSilenBaskaUcYoktur()
    {
        var uclar = fikstur.Kimlik.Uygulama.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(uc => (Yontem: uc.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0] ?? "GET", Adres: uc.RoutePattern.RawText!))
            .ToList();

        uclar.Where(uc => uc.Yontem == "DELETE").Should().OnlyContain(uc => !uc.Adres.Contains("belge"));
        uclar.Where(uc => uc.Adres.Contains("saklama-suresi")).Select(uc => uc.Yontem).Order()
            .Should().Equal("GET", "GET", "GET", "POST", "POST", "PUT");
    }

    /// <summary>Kabul ölçütü: başka kişinin, başka firmanın ya da hiç olmayan belge aynı yanıtı alır; öteki firmada aynı numaralar vardır.</summary>
    [Fact]
    public async Task BaskasininBelgesi_YokGibidir_OtekiFirmaEtkilenmez()
    {
        var (a, b) = (await Saklamalar.KurAsync(fikstur), await Saklamalar.KurAsync(fikstur));
        var ayse = await a.AyrilanAsync(turler: "photo");
        var can = await a.AyrilanAsync(ad: "Can", turler: "photo");
        var otekiAyse = await b.AyrilanAsync(turler: "photo");
        var (ayseninki, caninki) = ((await a.DolanlarAsync(ayse))[0], (await a.DolanlarAsync(can))[0]);
        (otekiAyse, (await b.DolanlarAsync(otekiAyse))[0].Id).Should().Be((ayse, ayseninki.Id), "denemenin anlamı numaraların aynı olmasına bağlı");

        foreach (var (personel, belge) in new[]
        {
            (ayse, caninki), (ayse, ayseninki with { Id = 9999 }), (9999, ayseninki), (ayse, Gonderi(1)),
        })
        {
            (await a.SilDeneAsync(personel, belge)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        (await a.SilDeneAsync(ayse, ayseninki, caninki)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (a.Dosyalar().Length, await a.SayAsync("DocumentErasures")).Should().Be((2, 0));

        await a.SilAsync(ayse, ayseninki);
        (await b.DosyaAsync(otekiAyse, ayseninki.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await b.SilinenlerAsync()).Items.Should().BeEmpty();
    }

    /// <summary>Kabul ölçütü: arşive girmemiş gönderiler de silinir; kabul edilenin gönderi kaydı arşivdeki belgesiyle birlikte boşalır.</summary>
    [Fact]
    public async Task Gonderiler_DeSilinir_KabulEdilenBelgesiyleGider()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var calisan = await firma.Yetkili.CalisanAsync(await firma.Yetkili.PersonelEkleAsync(giris: Saklamalar.Giris));
        foreach (var tur in new[] { "photo", "diploma", "family_register", "identity_card" })
        {
            (await calisan.GonderDeneAsync(tur, aciklama: "uydurma açıklama")).EnsureSuccessStatusCode();
        }

        (await firma.Yetkili.ReddetAsync(calisan.Personel, 2, "okunmuyor")).EnsureSuccessStatusCode();
        (await calisan.PostaAsync("ben/belgeler/3/geri-al")).EnsureSuccessStatusCode();
        (await firma.Yetkili.KabulAsync(calisan.Personel, 4, new DocumentDetails { Type = "identity_card" })).EnsureSuccessStatusCode();
        await firma.Yetkili.CikisYazAsync(calisan.Personel, Saklamalar.EskiAyrilis);
        var belgeler = await firma.DolanlarAsync(calisan.Personel);
        belgeler.Should().HaveCount(4);
        await Saklamalar.ReddedilirAsync(await firma.SilDeneAsync(calisan.Personel, Gonderi(4)), "record_changed");

        (await firma.SilAsync(calisan.Personel, [.. belgeler])).Should().Be(0);

        firma.Dosyalar().Should().BeEmpty();
        Sifreli().IsMatch(await firma.TablolarAsync()).Should().BeFalse("okunabilir hiçbir şey kalmaz");
        (await firma.SilinenlerAsync()).Items.Select(k => (k.Type, k.IsSubmission)).Should().BeEquivalentTo(
            [("photo", true), ("diploma", true), ("family_register", true), ("identity_card", false)]);
        (await firma.Yetkili.GelenlerAsync()).Should().BeEmpty();

        // Yeniden işe alınsa da silinen belge ona ya da firmaya geri görünmez.
        await firma.Yetkili.YenidenIseAlAsync(calisan.Personel, new DateOnly(2020, 1, 6));
        await firma.Yetkili.CalisanAsync(calisan.Personel, calisan.Eposta, calisan.Token);
        var benim = await calisan.OkuAsync<MyDocumentsDto>("ben/belgeler");
        (benim.OnFile.Count, benim.Submissions.Count).Should().Be((0, 0));
        (await calisan.GetirAsync("ben/dosyam/1/dosya")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await calisan.GetirAsync("ben/belgeler/1/dosya")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Kabul ölçütü: başka kişinin gönderisi, kendi süresi dolmuş olsa da bu kişinin adresinden silinemez.</summary>
    [Fact]
    public async Task BaskasininGonderisi_YokGibidir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var gonderen = await firma.Yetkili.CalisanAsync(await firma.Yetkili.PersonelEkleAsync(giris: Saklamalar.Giris));
        await gonderen.GonderAsync("photo");
        await firma.Yetkili.CikisYazAsync(gonderen.Personel, Saklamalar.EskiAyrilis);
        var can = await firma.AyrilanAsync(ad: "Can", turler: "photo");
        var gonderi = (await firma.DolanlarAsync(gonderen.Personel)).Single();
        var caninki = (await firma.DolanlarAsync(can)).Single();

        (await firma.SilDeneAsync(can, gonderi)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firma.SilDeneAsync(can, caninki, gonderi)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (firma.Dosyalar().Length, await firma.SayAsync("DocumentErasures")).Should().Be((2, 0));
    }

    /// <summary>Kabul ölçütü: kişinin "bekliyor" diye gördüğü gönderi arada reddedildiyse silinmez, yeniden bakması istenir.</summary>
    [Fact]
    public async Task ListelendiktenSonraSonuclananGonderi_Silinmez()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var calisan = await firma.Yetkili.CalisanAsync(await firma.Yetkili.PersonelEkleAsync(giris: Saklamalar.Giris));
        await calisan.GonderAsync("photo");
        await firma.Yetkili.CikisYazAsync(calisan.Personel, Saklamalar.EskiAyrilis);
        var gorulen = (await firma.DolanlarAsync(calisan.Personel)).Single();
        (await firma.Yetkili.ReddetAsync(calisan.Personel, gorulen.Id, "okunmuyor")).EnsureSuccessStatusCode();

        await Saklamalar.ReddedilirAsync(await firma.SilDeneAsync(calisan.Personel, gorulen), "record_changed");

        firma.Dosyalar().Should().HaveCount(1);
        (await firma.SilAsync(calisan.Personel, [.. await firma.DolanlarAsync(calisan.Personel)])).Should().Be(0);
        (await firma.SilDeneAsync(calisan.Personel, gorulen)).StatusCode.Should().Be(HttpStatusCode.OK, "silinmiş gönderi için istek yinelenebilir");
    }

    /// <summary>Silinen belgenin yükleme formu yeniden gönderilirse hata değil, daha önce kaydedildiği yanıtı döner; dosya kalmaz.</summary>
    [Fact]
    public async Task SilinenBelgeninFormuYinelenirse_DahaOnceKaydedildiDenir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var personel = await firma.Yetkili.PersonelEkleAsync(giris: Saklamalar.Giris);
        var gonderim = Guid.NewGuid();
        (await YukleAsync()).EnsureSuccessStatusCode();
        await firma.Yetkili.CikisYazAsync(personel, Saklamalar.EskiAyrilis);
        await firma.SilAsync(personel, [.. await firma.DolanlarAsync(personel)]);

        await Saklamalar.ReddedilirAsync(await YukleAsync(), "already_submitted");

        firma.Dosyalar().Should().BeEmpty();

        Task<HttpResponseMessage> YukleAsync() =>
            firma.Yetkili.YukleAsync($"personel/{personel}/belgeler", new DocumentDetails { Type = "photo" }, gonderim: gonderim);
    }

    /// <summary>Kabul ölçütü: silmenin kaydı değiştirilemez ve silinemez; silinen satır yeniden doldurulamaz.</summary>
    [Fact]
    public async Task SilmeninKaydi_DegistirilemezVeSilinemez()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var personel = await firma.AyrilanAsync(turler: "photo");
        await firma.SilAsync(personel, [.. await firma.DolanlarAsync(personel)]);
        var once = (await firma.SilinenlerAsync()).Items;

        foreach (var sql in new[]
        {
            "UPDATE DocumentErasures SET ApprovedByEmail = N'baskasi@ornek.test'",
            "UPDATE DocumentErasures SET FileRemovedAtUtc = NULL",
            "UPDATE DocumentErasures SET FileRemovedAtUtc = SYSUTCDATETIME()",
            "DELETE FROM DocumentErasures",
            "DELETE FROM EmployeeDocuments",
            "UPDATE EmployeeDocuments SET FileNameProtected = N'x'",
        })
        {
            await FluentActions.Awaiting(() => TestSunucusu.CalistirAsync(firma.Veritabani, sql)).Should().ThrowAsync<SqlException>(sql);
        }

        (await firma.SilinenlerAsync()).Items.Should().BeEquivalentTo(once);
    }

    /// <summary>Kabul ölçütü: belgeyi vaktiyle kimin açtığı, belge silindikten sonra da kayıttadır.</summary>
    [Fact]
    public async Task ErisimKaydi_BelgeSilinseDeDurur()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var personel = await firma.AyrilanAsync(turler: "photo");
        var belgeler = await firma.DolanlarAsync(personel);
        (await firma.DosyaAsync(personel, belgeler[0].Id)).EnsureSuccessStatusCode();
        var once = await ErisimlerAsync();

        await firma.SilAsync(personel, [.. belgeler]);

        (await ErisimlerAsync()).Should().BeEquivalentTo(once).And.ContainSingle().Which.Type.Should().Be("photo");

        async Task<IReadOnlyList<DocumentOpeningDto>> ErisimlerAsync() =>
            (await firma.Yetkili.OkuAsync<PagedResult<DocumentOpeningDto>>("belge-erisimleri")).Items;
    }

    /// <summary>İcra dosyasının kaydı kalır, silinen yazısına bağlantısı kalkar.</summary>
    [Fact]
    public async Task IcraKaydi_YazisiSilinseDeKalir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var personel = await firma.Yetkili.PersonelEkleAsync(giris: Saklamalar.Giris);
        var yazi = await firma.Yetkili.ArsiveEkleAsync(personel, "wage_attachment");
        var icra = new GarnishmentCard
        {
            Office = "Deneme 3. İcra Dairesi", FileNumber = "2004/90001 Esas", ServedOn = new DateOnly(2004, 10, 5),
            DeductionType = DeductionType.Enforcement, DebtAmount = 1_000m, Rate = "1/4", Status = GarnishmentStatus.Open, DocumentId = yazi.Id,
        };
        await Kisi.OkuAsync<GarnishmentDto>(await firma.Yetkili.PostaAsync(
            $"personel/{personel}/icra", new { requestId = Guid.NewGuid(), garnishment = icra }));
        await firma.Yetkili.CikisYazAsync(personel, Saklamalar.EskiAyrilis);

        await firma.SilAsync(personel, [.. await firma.DolanlarAsync(personel)]);

        (await firma.Yetkili.OkuAsync<List<GarnishmentDto>>($"personel/{personel}/icra"))
            .Should().ContainSingle().Which.Garnishment.Should().Be(icra with { DocumentId = null });
    }

    /// <summary>Süresi dolduğu için silinen zorunlu belge ayrılanda eksik sayılmaz, hatırlatması gitmez; yeniden işe alınırsa istenir.</summary>
    [Fact]
    public async Task SilinenZorunluBelge_AyrilandanYenidenIstenmez()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var personel = await firma.AyrilanAsync(turler: ["identity_card", "photo"]);
        (await EksikleriAsync()).Should().NotContain("identity_card").And.Contain("sgk_entry");

        await firma.SilAsync(personel, [.. await firma.DolanlarAsync(personel)]);
        (await EksikleriAsync()).Should().NotContain("identity_card").And.Contain("sgk_entry");

        await firma.Yetkili.YenidenIseAlAsync(personel, new DateOnly(2020, 1, 6));
        (await EksikleriAsync()).Should().Contain("identity_card");

        await firma.Yetkili.CikisYazAsync(personel, DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)));
        (await EksikleriAsync()).Should().Contain("identity_card", "ikinci dönemin belgesi hiç yüklenmedi");

        async Task<IReadOnlyList<string>> EksikleriAsync() =>
            (await firma.Yetkili.OkuAsync<CompanyGapsDto>("eksik-belgeler")).Employees.Single(k => k.Id == personel).Missing;
    }

    /// <summary>Belgenin, sahibinin ve onaylayanın adı en ayrıntılı günlükte de geçmez.</summary>
    [Fact]
    public async Task KisiselMetinler_GunlugeDusmez()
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
        var firma = await Saklamalar.KurAsync(fikstur);
        var izlenen = firma.Uygulamada(uygulama);
        var personel = await firma.AyrilanAsync(ad: "Zülküf", turler: ["photo", "sgk_entry"]);

        await izlenen.SureYazAsync(4);
        var belgeler = await izlenen.DolanlarAsync(personel);
        await izlenen.SilAsync(personel, belgeler[0]);
        File.Delete(await firma.DosyaYoluAsync(belgeler[1].Id));
        Directory.CreateDirectory(await firma.DosyaYoluAsync(belgeler[1].Id));
        (await izlenen.SilAsync(personel, belgeler[1])).Should().Be(1, "kaldırılamayan dosyanın günlüğü de denensin");
        await izlenen.SilinenlerAsync();

        var yazilanlar = gunluk.Olaylar.Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception).ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [DocumentErasures]")).And.Contain(y => y.Contains("diskten kaldırılamadı"));
        yazilanlar.Where(y => y.Contains("Zülküf") || y.Contains(firma.Yetkili.Eposta) || y.Contains("raporu") || y.Contains("uydurma açıklama"))
            .Should().BeEmpty();
    }

    private static ExpiredDocumentDto Gonderi(int id, ExpiredDocumentState durum = ExpiredDocumentState.SubmissionPending) => new(id, durum, null, "photo", null, default, default, false);

    /// <summary>Data Protection'ın yazdığı metin her zaman böyle başlar.</summary>
    [GeneratedRegex("CfDJ8[A-Za-z0-9_-]+")]
    private static partial Regex Sifreli();
}
