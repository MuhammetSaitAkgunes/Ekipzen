using System.Net;
using System.Text.Json;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Leave;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using FluentAssertions;

namespace Ekipzen.Tests.Integration.Calisan;

/// <summary>Çalışanın izin istemesi, geri alması ve bakiyesini görmesi; karar firmadadır.</summary>
public sealed class CalisanIzniTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string Ilk = "2026-11-02";
    private const string Son = "2026-11-04";

    /// <summary>Kabul ölçütü: çalışan ister, firma kendi ekranında görüp onaylar, çalışan sonucu ve kalan gününü görür.</summary>
    [Fact]
    public async Task IstenenIzin_FirmayaDuser_OnaylanincaBakiyedenIner()
    {
        var (calisan, firma) = await KurAsync();
        var once = (await calisan.IzinlerAsync()).Available;
        once.Should().BeGreaterThanOrEqualTo(14).And.Be((await firma.HesapAsync()).Available, "iki taraf aynı sayıyı görür");

        var istenen = await calisan.IzinIsteAsync(Ilk, Son, not: "Köye gideceğim");

        (istenen.Status, istenen.Days, istenen.CanTakeBack).Should().Be((LeaveRequestStatus.Pending, 3, true));
        var bekleyen = await calisan.IzinlerAsync();
        (bekleyen.Available, bekleyen.PendingDays).Should().Be((once, 3));
        var gelen = (await firma.FirmaninIzinleriAsync("?status=Pending")).Items.Should().ContainSingle().Which.Request;
        (gelen.RequestedByEmployee, gelen.Leave.Note).Should().Be((true, "Köye gideceğim"));

        await firma.OnaylaAsync(gelen);

        var sonra = await calisan.IzinlerAsync();
        (sonra.Available, sonra.PendingDays).Should().Be((once - 3, 0));
        var onayli = sonra.Requests.Should().ContainSingle().Which;
        (onayli.Status, onayli.CanTakeBack).Should().Be((LeaveRequestStatus.Approved, false));
        (await calisan.IzinGeriAlAsync(onayli.Id, onayli.Version)).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "onaylanmış izni ancak firma iptal eder");
        (await calisan.IzinlerAsync()).Available.Should().Be(once - 3);
    }

    [Fact]
    public async Task BekleyenTalebi_KendisiGeriAlir_KararVerilemezOlur()
    {
        var (calisan, firma) = await KurAsync();
        var istenen = await calisan.IzinIsteAsync(Ilk, Son);
        var gelen = (await firma.OkuAsync()).Requests.Single();

        var alinan = await Kisi.OkuAsync<MyLeaveDto>(await calisan.IzinGeriAlAsync(istenen.Id, istenen.Version));

        (alinan.Status, alinan.CanTakeBack).Should().Be((LeaveRequestStatus.Cancelled, false));
        (await firma.OnaylaDeneAsync(gelen)).StatusCode.Should().Be(HttpStatusCode.Conflict, "firma eski ekrana bakıyordu");
        (await calisan.IzinIsteDeneAsync(Ilk, Son)).StatusCode.Should().Be(HttpStatusCode.OK, "aynı günler yeniden istenebilir");
    }

    /// <summary>Çalışan yalnız kendi açtığını geri alır; firmanın girdiği bekleyen izin onun değildir.</summary>
    [Fact]
    public async Task FirmaninGirdigiIzni_CalisanGeriAlamaz_NotunuDaGormez()
    {
        var (calisan, firma) = await KurAsync();
        await firma.GirAsync(Izinler.IzinKarti(Ilk, Son) with { Note = "firmaya-ozel-not" });

        var ham = await (await calisan.GetirAsync("ben/izinler")).Content.ReadAsStringAsync();
        var girilen = (await calisan.IzinlerAsync()).Requests.Should().ContainSingle().Which;

        ham.Should().NotContain("firmaya-ozel-not");
        (girilen.Note, girilen.CanTakeBack).Should().Be((null, false));
        (await calisan.IzinGeriAlAsync(girilen.Id, girilen.Version)).IsSuccessStatusCode.Should().BeFalse();
        (await firma.OkuAsync()).Requests.Single().Status.Should().Be(LeaveRequestStatus.Pending);
    }

    /// <summary>
    /// Kabul ölçütü: firmanın kendi gerekçesi çalışana sızmaz. Alan adları da sabittir: yeni bir alan bu listeye bilerek
    /// eklenmeden çalışana gidemez.
    /// </summary>
    [Theory]
    [InlineData("ret")]
    [InlineData("iptal")]
    public async Task KararVerilince_YalnizCalisanaYazilanAciklamaGorunur(string islem)
    {
        var (calisan, firma) = await KurAsync();
        await calisan.IzinIsteAsync(Ilk, Son, not: "kendi-notum");
        var gelen = (await firma.OkuAsync()).Requests.Single();

        var kapanan = await Kisi.OkuAsync<LeaveRequestDto>(await firma.KapatDeneAsync(
            gelen, islem, "firma-ici-gerekce", "O hafta sayım var."));

        (kapanan.Reason, kapanan.MessageToEmployee).Should().Be(("firma-ici-gerekce", "O hafta sayım var."));
        var ham = await (await calisan.GetirAsync("ben/izinler")).Content.ReadAsStringAsync();
        ham.Should().NotContain("firma-ici").And.Contain("sayım var").And.Contain("kendi-notum");
        using var json = JsonDocument.Parse(ham);
        AlanlarOf(json.RootElement).Should().BeEquivalentTo("available", "pendingDays", "lacksOpening", "requests");
        AlanlarOf(json.RootElement.GetProperty("requests")[0]).Should().BeEquivalentTo(
            "id", "version", "type", "startDate", "endDate", "status", "days", "note", "message", "canTakeBack");

        static IEnumerable<string> AlanlarOf(JsonElement nesne) => nesne.EnumerateObject().Select(o => o.Name);
    }

    /// <summary>Çalışana bir şey yazılmadıysa gerekçe onun yerine geçmez.</summary>
    [Fact]
    public async Task YalnizGerekceYazilirsa_CalisanAciklamaGormez()
    {
        var (calisan, firma) = await KurAsync();
        await calisan.IzinIsteAsync(Ilk, Son);
        await firma.KapatDeneAsync((await firma.OkuAsync()).Requests.Single(), "ret", "firma-ici-gerekce");

        (await calisan.IzinlerAsync()).Requests.Should().ContainSingle().Which.Message.Should().BeNull();
        (await (await calisan.GetirAsync("ben/izinler")).Content.ReadAsStringAsync()).Should().NotContain("firma-ici");
    }

    [Fact]
    public async Task CalisanaAciklama_VeritabanindaSifreliDurur()
    {
        var (calisan, firma) = await KurAsync();
        await calisan.IzinIsteAsync(Ilk, Son, not: "uydurma-not");
        await firma.KapatDeneAsync((await firma.OkuAsync()).Requests.Single(), "ret", "uydurma-gerekce", "uydurma-aciklama");

        var satir = await TestSunucusu.OkuAsync<string>(
            firma.Firma.DatabaseName, "SELECT (SELECT * FROM LeaveRequests FOR XML PATH)");

        satir.Should().Contain("MessageToEmployeeProtected").And.NotContain("uydurma");
    }

    /// <summary>Firmanın hesap defteri (devir, düzeltme, açıklamaları) çalışana gitmez; yalnız sonuç gider.</summary>
    [Fact]
    public async Task ElleDuzeltmeninAciklamasi_CalisanaGitmez_BakiyeyiEtkiler()
    {
        var (calisan, firma) = await KurAsync();
        var once = (await calisan.IzinlerAsync()).Available;
        (await firma.HareketDeneAsync(new LeaveAdjustment
        {
            Kind = LeaveMovementKind.Adjustment, Date = Izinler.Tarih("2026-06-01"), Days = -2, Note = "firmaya-ozel-duzeltme",
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        (await calisan.IzinlerAsync()).Available.Should().Be(once - 2);
        (await (await calisan.GetirAsync("ben/izinler")).Content.ReadAsStringAsync()).Should().NotContain("firmaya-ozel");
    }

    /// <summary>Telefonun bağlantısı kopup istek yinelenince ikinci talep açılmaz.</summary>
    [Fact]
    public async Task AyniGonderim_IkinciTalepAcmaz()
    {
        var (calisan, _) = await KurAsync();
        var gonderim = Guid.NewGuid();

        var ilk = await Kisi.OkuAsync<MyLeaveDto>(await calisan.IzinIsteDeneAsync(Ilk, Son, gonderim: gonderim));
        var ikinci = await Kisi.OkuAsync<MyLeaveDto>(await calisan.IzinIsteDeneAsync(Ilk, Son, gonderim: gonderim));

        ikinci.Id.Should().Be(ilk.Id);
        (await calisan.IzinlerAsync()).Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task GecersizTalep_FirmaninkiyleAyniKurallaReddedilir()
    {
        var (calisan, _) = await KurAsync();
        await calisan.IzinIsteAsync(Ilk, Son);

        (await calisan.IzinIsteDeneAsync(Son, Ilk)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await calisan.IzinIsteDeneAsync("2027-04-01", "2027-04-02", "uydurma-tur")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await calisan.IzinIsteDeneAsync("2026-11-03", "2026-11-06")).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "aynı günlerde bekleyen talep var");
    }

    /// <summary>Firmanın da çalışanın da okuduğu iletiler kişiden "personel" diye söz etmez, yapamayacağı işi istemez.</summary>
    [Fact]
    public async Task CalisaninOkuduguIletiler_OnaSoylenir()
    {
        var (calisan, _) = await KurAsync();
        await calisan.IzinIsteAsync(Ilk, Son);
        var duzensiz = await (await FirmaTarafi.YetkiliAsync(fikstur)).CalisanAsync();

        string[] iletiler =
        [
            await IletiAsync(await calisan.IzinIsteDeneAsync(Ilk, Son)),
            await IletiAsync(await calisan.IzinIsteDeneAsync("2020-03-02", "2020-03-03")),
            await IletiAsync(await duzensiz.IzinIsteDeneAsync(Ilk, Son)),
        ];

        iletiler.Should().AllSatisfy(i => i.Should().NotContainEquivalentOf("personel").And.NotContain("yazılmalı"));

        static async Task<string> IletiAsync(HttpResponseMessage yanit)
        {
            yanit.IsSuccessStatusCode.Should().BeFalse();
            return await yanit.Content.ReadAsStringAsync();
        }
    }

    /// <summary>Onay ile geri alma aynı anda gelirse yalnız biri olur; kayıt ikisinin karışımı kalmaz.</summary>
    [Fact]
    public async Task OnayIleGeriAlma_AyniAndaGelirse_BiriOlur()
    {
        var (calisan, firma) = await KurAsync();
        var istenen = await calisan.IzinIsteAsync(Ilk, Son);
        var gelen = (await firma.OkuAsync()).Requests.Single();

        var yanitlar = await Task.WhenAll(
            firma.OnaylaDeneAsync(gelen), calisan.IzinGeriAlAsync(istenen.Id, istenen.Version));

        yanitlar.Select(y => y.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
    }

    private async Task<(CalisanKisi Calisan, Izinler Firma)> KurAsync()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        var firma = new Izinler(fikstur, yetkili.Firma, yetkili.Token, calisan.Personel);
        (await firma.DuzenYazAsync(Izinler.DuzenGunu, Izinler.Hafta())).EnsureSuccessStatusCode();
        await firma.AcilisAsync("2026-01-06", 14);
        return (calisan, firma);
    }
}
