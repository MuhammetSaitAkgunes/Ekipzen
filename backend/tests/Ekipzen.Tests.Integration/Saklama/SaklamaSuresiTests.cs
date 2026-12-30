using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Domain.Documents;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Tests.Integration.Saklama;

/// <summary>Sürenin seçimi, süresi dolanların listesi ve kimin görebildiği; gerçek erişim kapısı ve SQL Server.</summary>
public sealed class SaklamaSuresiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private static DateOnly Bugun => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    /// <summary>Kabul ölçütü: seçilmemişse beş yıldır; firma değiştirir, kimin ne zaman ne seçtiği kalır.</summary>
    [Fact]
    public async Task Sure_BesYildir_FirmaDegistirir_GecmisiKalir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var ilk = await firma.SureAsync();
        (ilk.Years, ilk.CurrentId, ilk.History.Count).Should().Be((5, null, 0));
        ilk.Minimums.Select(m => (m.Years, m.Start)).Should().Equal(
            (10, RetentionStart.NextCalendarYear), (11, RetentionStart.NextCalendarYear), (15, RetentionStart.LeavingDay));
        ilk.Minimums.Should().OnlyContain(m => m.Sources.Count > 0 && m.Types.Count > 0);

        await firma.SureYazAsync(8);
        var son = await firma.SureYazAsync(3);

        son.Years.Should().Be(3);
        son.History.Select(d => d.Years).Should().Equal(3, 8);
        son.History.Should().OnlyContain(d => d.SetByName == "Ayşe Yılmaz" && d.SetAtUtc > DateTime.UtcNow.AddMinutes(-5));
        (await firma.SureYazAsync(3)).History.Should().HaveCount(2, "aynı süre yeniden seçilince geçmişe satır yazılmaz");
        foreach (var yil in new[] { 0, 41, -1 })
        {
            (await firma.SureYazDeneAsync(yil, son.CurrentId)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }

    /// <summary>Süre, kişinin görmediği bir değişikliğin üstüne yazılmaz; yanıtı ulaşmayan istek yinelenir.</summary>
    [Fact]
    public async Task Sure_BaskasininDegisikliginiEzmez()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        (await firma.SureYazDeneAsync(7, null)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await firma.SureYazDeneAsync(7, null)).StatusCode.Should().Be(HttpStatusCode.OK, "aynı istek yinelendi");
        await Saklamalar.ReddedilirAsync(await firma.SureYazDeneAsync(9, null), "record_changed");
        await Saklamalar.ReddedilirAsync(await firma.SureYazDeneAsync(9, 999), "record_changed");

        (await firma.SureAsync()).History.Select(d => d.Years).Should().Equal(7);
    }

    [Fact]
    public async Task Sure_AyniAndaDegistirilir_BiriKalir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);

        var farkli = await Task.WhenAll(Enumerable.Range(6, 8).Select(yil => firma.SureYazDeneAsync(yil, null)));
        farkli.Count(y => y.StatusCode == HttpStatusCode.OK).Should().Be(1);
        farkli.Count(y => y.StatusCode == HttpStatusCode.Conflict).Should().Be(7);

        var gorulen = (await firma.SureAsync()).CurrentId;
        var ayni = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => firma.SureYazDeneAsync(20, gorulen)));
        ayni.Should().OnlyContain(y => y.StatusCode == HttpStatusCode.OK);
        (await firma.SureAsync()).History.Should().HaveCount(2);
    }

    /// <summary>Kabul ölçütü: süre ayrılınca başlar. Dolduğu gün belge hâlâ saklanır, ertesi gün listelenir; firma uzatınca düşer.</summary>
    [Fact]
    public async Task Dolanlar_AyrilistanSayilir_ErtesiGunListelenir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var dunDoldu = await firma.AyrilanAsync(Bugun.AddYears(-5).AddDays(-1), "Dün", "photo", "employment_contract");
        var bugunDoluyor = await firma.AyrilanAsync(Bugun.AddYears(-5), "Bugün", "photo");
        await firma.AyrilanAsync(Saklamalar.EskiAyrilis, "Belgesiz");

        var liste = await firma.DolanlarAsync();

        liste.Total.Should().Be(1);
        var kisi = liste.Items.Should().ContainSingle().Which;
        (kisi.EmployeeId, kisi.FirstName, kisi.LeftOn).Should().Be((dunDoldu, "Dün", Bugun.AddYears(-5).AddDays(-1)));
        var belge = kisi.Documents.Should().ContainSingle("sözleşmenin yasal alt sınırı daha uzundur").Which;
        (belge.Type, belge.State, belge.FileName, belge.KeptUntil).Should().Be(
            ("photo", ExpiredDocumentState.OnFile, Kisi.DosyaAdi, Bugun.AddDays(-1)));

        await firma.SureYazAsync(4);
        (await firma.DolanlarAsync(bugunDoluyor)).Should().ContainSingle();
        await firma.SureYazAsync(6);
        (await firma.DolanlarAsync()).Items.Should().BeEmpty();
    }

    /// <summary>Kabul ölçütü: firma süreyi kısaltsa da yasal alt sınırı olan tür ondan önce listelenmez.</summary>
    [Fact]
    public async Task AltSiniriOlanTur_FirmaKisaSeceBile_Bekler()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        await firma.SureYazAsync(1);
        var sekizYil = await firma.AyrilanAsync(Bugun.AddYears(-8), "Sekiz", "photo", "sgk_entry", "health_report");
        var onIkiYil = await firma.AyrilanAsync(Bugun.AddYears(-12), "On iki", "photo", "sgk_entry", "health_report");
        var onAltiYil = await firma.AyrilanAsync(Bugun.AddYears(-16), "On altı", "photo", "sgk_entry", "health_report");

        (await firma.DolanlarAsync(sekizYil)).Select(b => b.Type).Should().Equal("photo");
        (await firma.DolanlarAsync(onIkiYil)).Select(b => b.Type).Should().Equal("photo", "sgk_entry");
        (await firma.DolanlarAsync(onAltiYil)).Select(b => b.Type).Should().Equal("photo", "sgk_entry", "health_report");
    }

    /// <summary>Kabul ölçütü: çalışanın belgesi ne kadar eski olursa olsun listelenmez; yeniden işe alınınca süre durur, son ayrılıştan yeniden sayılır.</summary>
    [Fact]
    public async Task CalisaninVeYenidenIseAlinaninBelgesi_Listelenmez()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var calisan = await firma.Yetkili.PersonelEkleAsync("Çalışan", Saklamalar.Giris);
        await firma.Yetkili.ArsiveEkleAsync(calisan, "photo");
        var donen = await firma.AyrilanAsync(ad: "Dönen", turler: "photo");
        (await firma.DolanlarAsync()).Items.Select(k => k.EmployeeId).Should().Equal(donen);

        await firma.Yetkili.YenidenIseAlAsync(donen, new DateOnly(2020, 1, 6));
        (await firma.DolanlarAsync()).Items.Should().BeEmpty();

        await firma.Yetkili.CikisYazAsync(donen, Bugun.AddYears(-3));
        (await firma.DolanlarAsync()).Items.Should().BeEmpty("ilk dönemin belgesi de son ayrılıştan sayılır");
        await firma.SureYazAsync(2);
        (await firma.DolanlarAsync()).Items.Select(k => k.EmployeeId).Should().Equal(donen);
    }

    /// <summary>Kabul ölçütü: geri çekilen belge ve arşive girmemiş gönderiler de listededir; kabul edilen gönderi iki kez sayılmaz.</summary>
    [Fact]
    public async Task GeriCekilenBelgeVeGonderiler_DeListelenir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var calisan = await firma.Yetkili.CalisanAsync(await firma.Yetkili.PersonelEkleAsync(giris: Saklamalar.Giris));
        var geriCekilen = await firma.Yetkili.ArsiveEkleAsync(calisan.Personel, "photo");
        (await firma.GeriCekAsync(calisan.Personel, geriCekilen.Id)).EnsureSuccessStatusCode();
        var (bekleyen, ret, geriAlinan, kabul) = (
            await calisan.GonderAsync("photo"), await calisan.GonderAsync("diploma"),
            await calisan.GonderAsync("family_register"), await calisan.GonderAsync("identity_card"));
        (await firma.Yetkili.ReddetAsync(calisan.Personel, ret.Id, "okunmuyor")).EnsureSuccessStatusCode();
        (await calisan.PostaAsync($"ben/belgeler/{geriAlinan.Id}/geri-al")).EnsureSuccessStatusCode();
        (await firma.Yetkili.KabulAsync(calisan.Personel, kabul.Id, new DocumentDetails { Type = "identity_card" })).EnsureSuccessStatusCode();
        await firma.Yetkili.CikisYazAsync(calisan.Personel, Saklamalar.EskiAyrilis);

        var liste = await firma.DolanlarAsync(calisan.Personel);

        liste.Select(b => (b.State, b.Type, b.FileName is null, b.Version is null)).Should().Equal(
            (ExpiredDocumentState.Withdrawn, "photo", false, false),
            (ExpiredDocumentState.OnFile, "identity_card", false, false),
            (ExpiredDocumentState.SubmissionPending, "photo", false, true),
            (ExpiredDocumentState.SubmissionRejected, "diploma", false, true),
            (ExpiredDocumentState.SubmissionTakenBack, "family_register", true, true));
        liste[2].Id.Should().Be(bekleyen.Id);
    }

    [Fact]
    public async Task Dolanlar_SayfalanirVeEnEskiBastaGelir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var kisiler = new List<int>();
        for (var i = 0; i < 5; i++)
        {
            kisiler.Add(await firma.AyrilanAsync(Saklamalar.EskiAyrilis.AddYears(-i), $"Kişi {i}", "photo"));
        }

        var ilk = await firma.DolanlarAsync("?pageSize=3");
        var ikinci = await firma.DolanlarAsync("?pageSize=3&page=2");

        (ilk.Total, ikinci.Total).Should().Be((5, 5));
        ilk.Items.Concat(ikinci.Items).Select(k => k.EmployeeId).Should().Equal(Enumerable.Reverse(kisiler));
        (await firma.DolanlarAsync("?page=9")).Items.Should().BeEmpty();
        foreach (var adres in new[] { "dolanlar?page=0", "dolanlar?pageSize=101", "silinenler?page=0", "silinenler?pageSize=0" })
        {
            (await firma.Yetkili.GetirAsync($"saklama-suresi/{adres}")).StatusCode.Should().Be(HttpStatusCode.BadRequest, adres);
        }
    }

    /// <summary>Kabul ölçütü: sorgu sayısı kişi ve belge sayısıyla artmaz.</summary>
    [Fact]
    public async Task SorguSayisi_KisiSayisiylaArtmaz()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var sayan = new SorguSayan();
        await using var uygulama = firma.Uygulama(sayan);
        var sayilan = firma.Uygulamada(uygulama);
        var ilk = await firma.AyrilanAsync(turler: "photo");
        var tekKiside = await SayAsync();
        var tekSilmede = await SilmeyiSayAsync(ilk);

        var son = 0;
        for (var i = 0; i < 6; i++)
        {
            son = await firma.AyrilanAsync(ad: $"Kişi {i}", turler: ["photo", "diploma", "sgk_entry"]);
        }

        (await SayAsync()).Should().Be(tekKiside);
        (await SilmeyiSayAsync(son)).Should().Be(tekSilmede);
        tekKiside.Should().BePositive();

        async Task<int> SayAsync()
        {
            sayan.Sayi = 0;
            await sayilan.DolanlarAsync();
            return sayan.Sayi;
        }

        async Task<int> SilmeyiSayAsync(int personel)
        {
            var belgeler = await firma.DolanlarAsync(personel);
            sayan.Sayi = 0;
            await sayilan.SilAsync(personel, [.. belgeler]);
            return sayan.Sayi;
        }
    }

    /// <summary>
    /// Kabul ölçütü: müşavire her uçta aynı ret gelir, numara var olsa da olmasa da; çalışana ve öteki firmaya, öyle bir
    /// firma yokmuş gibi yanıt verilir.
    /// </summary>
    [Fact]
    public async Task YalnizFirmaYetkilisi_GorurVeSiler()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var calisan = await firma.Yetkili.CalisanAsync();
        var ayrilan = await firma.AyrilanAsync(turler: "photo");
        var belgeler = await firma.DolanlarAsync(ayrilan);
        var musavir = await firma.Yetkili.MusavirAsync();
        var komsu = await FirmaTarafi.YetkiliAsync(fikstur);

        foreach (var iste in Istekler(belgeler, ayrilan, 9999))
        {
            var ret = await iste(musavir);
            ret.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await Kisi.SorunAsync(ret)).Code.Should().Be("company_admin_required");
            await YokGibiAsync(await iste(calisan), await iste(YokFirma(calisan)));
            await YokGibiAsync(await iste(komsu with { Firma = firma.Yetkili.Firma }), await iste(YokFirma(komsu)));
        }

        (await MetinAsync(await SilAsync(musavir, ayrilan))).Should().Be(await MetinAsync(await SilAsync(musavir, 9999)));
        (await firma.DolanlarAsync(ayrilan)).Should().BeEquivalentTo(belgeler);
        firma.Dosyalar().Should().HaveCount(1);

        Task<HttpResponseMessage> SilAsync(Kisi kisi, int personel) =>
            kisi.PostaAsync($"personel/{personel}/saklama-suresi/sil", Saklamalar.Istek(belgeler));
    }

    private static Kisi YokFirma(Kisi kisi) =>
        kisi with { Firma = new() { Name = "Yok", DatabaseName = "Yok", DatabaseStamp = Guid.Empty, CreatedAtUtc = default } };

    private static List<Func<Kisi, Task<HttpResponseMessage>>> Istekler(IReadOnlyList<ExpiredDocumentDto> belgeler, params int[] kisiler) =>
    [
        kisi => kisi.GetirAsync("saklama-suresi"),
        kisi => kisi.GonderAsync(HttpMethod.Put, "saklama-suresi", JsonContent.Create(new { years = 1 })),
        kisi => kisi.GetirAsync("saklama-suresi/dolanlar"),
        kisi => kisi.GetirAsync("saklama-suresi/silinenler"),
        kisi => kisi.PostaAsync("saklama-suresi/tamamla"),
        .. kisiler.Select(personel => (Func<Kisi, Task<HttpResponseMessage>>)(kisi =>
            kisi.PostaAsync($"personel/{personel}/saklama-suresi/sil", Saklamalar.Istek(belgeler)))),
    ];

    private static async Task YokGibiAsync(HttpResponseMessage yanit, HttpResponseMessage olmayan)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.NotFound);
        olmayan.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await MetinAsync(yanit)).Should().Be(await MetinAsync(olmayan));
    }

    /// <summary>Yanıtın, isteğin izleme numarası dışındaki metni.</summary>
    private static async Task<string> MetinAsync(HttpResponseMessage yanit)
    {
        var metin = await yanit.Content.ReadAsStringAsync();
        if (metin.Length == 0)
        {
            return metin;
        }

        var sorun = JsonSerializer.Deserialize<ProblemDetails>(metin)!;
        return $"{sorun.Status} {sorun.Title} {sorun.Detail} {string.Join(',', sorun.Extensions.Keys)}";
    }
}
