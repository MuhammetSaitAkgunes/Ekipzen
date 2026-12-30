using System.Net;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Tests.Integration.Bordro;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kapanis;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ekipzen.Tests.Integration.Hatirlatma;

/// <summary>Müşavirin bütün firmalarını tek listede görmesi: gerçek SQL Server ve gerçek erişim kapısıyla.</summary>
public sealed class MusavirPaneliTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>, IAsyncLifetime
{
    private static readonly DateOnly Ekim = new(2026, 10, 1);
    private static readonly DateOnly Kasim = new(2026, 11, 1);

    private WebApplicationFactory<Program> _uygulama = null!;

    public Task InitializeAsync()
    {
        _uygulama = Hatirlatmalar.SabitSaatli(fikstur);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _uygulama.DisposeAsync();

    /// <summary>Kabul ölçütü: müşavir hangi firmanın neyi beklediğini firmaya girmeden görür, yetkisiz olduğu firmayı görmez.</summary>
    [Fact]
    public async Task Musavir_FirmalarininNeyiBekledigini_TekListedeGorur()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var rahat = await musavir.FirmaAsync("A Rahat");
        var bekleyen = await musavir.FirmaAsync("B Bekleyen");
        var kendi = await fikstur.KuruluFirmaAsync("Kendi Firması", musavir.Eposta);
        var yetkisiz = await fikstur.KuruluFirmaAsync("Yetkisiz Ltd.");
        await musavir.PersonelAsync(kendi);
        await musavir.PersonelAsync(yetkisiz, "Gizli");
        var personel = await musavir.PersonelAsync(bekleyen);
        foreach (var tur in new[] { "identity_card", "employment_contract", "sgk_entry", "privacy_notice" })
        {
            await musavir.BelgeAsync(bekleyen, personel, tur);
        }

        await musavir.BelgeAsync(bekleyen, personel, "health_report", Hatirlatmalar.Bugun.AddDays(-1));
        await musavir.BelgeAsync(bekleyen, personel, "driving_license", Hatirlatmalar.Bugun.AddDays(-30));
        await musavir.BelgeAsync(bekleyen, personel, "work_permit", Hatirlatmalar.Bugun);

        var panel = await musavir.PanelAsync();

        panel.Select(f => (f.Id, f.Name)).Should().Equal((bekleyen.Id, "B Bekleyen"), (rahat.Id, "A Rahat"));
        panel[0].Status.Should().BeEquivalentTo(new PanelStatusDto(
            [new AwaitedMonth(Kasim, IsReopened: false)], Expired: 2, Missing: 1, Payrolls: [], ConcernsCompany: true, LastReminder: null));
        panel[1].Status.Should().BeEquivalentTo(new PanelStatusDto([], 0, 0, [], ConcernsCompany: false, LastReminder: null));
    }

    /// <summary>Kapanış, geri açma ve bordro onayı panelde karşılığını bulur.</summary>
    [Fact]
    public async Task AyVeBordro_HerAdimdaDogruGorunur()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var firma = yetkili.Kapanis.Izin.Firma;
        await fikstur.MusavirYapAsync(firma.Id, musavir.Eposta);
        var bordro = new Bordrolar(new Kapanislar(new(new(yetkili.Kapanis.Izin with { Token = musavir.Token }))));
        async Task<PanelStatusDto> DurumAsync() => (await musavir.PanelAsync()).Single().Status!;

        (await DurumAsync()).Months.Should().Equal(new AwaitedMonth(Kasim, false));

        var kapanis = await yetkili.Kapanis.KapatAsync();
        var kapali = await DurumAsync();
        kapali.Months.Should().BeEmpty("Kasımdan önce hiç ay kapatılmadı, eskiler istenmez");
        kapali.Payrolls.Should().Equal(new AwaitedPayroll(Kasim, CanBeCalculated: true));

        var onay = await bordro.OnaylaAsync();
        (await DurumAsync()).Payrolls.Should().BeEmpty();

        (await bordro.GeriAlDeneAsync(onay)).EnsureSuccessStatusCode();
        (await DurumAsync()).Payrolls.Should().ContainSingle();

        await yetkili.Kapanis.GeriAcAsync(kapanis);
        var acik = await DurumAsync();
        acik.Months.Should().Equal(new AwaitedMonth(Kasim, IsReopened: true));
        acik.Payrolls.Should().BeEmpty("önce ay kapanmalı");
    }

    /// <summary>Onaysız kalan eski ay, sonraki ay onaylansa da listeden düşmez.</summary>
    [Fact]
    public async Task OnaysizEskiAy_SonrakiOnaylansaDaGorunur()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var yetkili = await Bordrolar.HazirAsync(fikstur, "2026-10");
        (await yetkili.GirdiYazAsync(Bordrolar.MatrahOf("2026-11"), "2026-11")).EnsureSuccessStatusCode();
        await fikstur.MusavirYapAsync(yetkili.Kapanis.Izin.Firma.Id, musavir.Eposta);
        await yetkili.Kapanis.KapatAsync("2026-10");
        await yetkili.Kapanis.KapatAsync("2026-11");
        async Task<IEnumerable<DateOnly>> BekleyenAsync() => (await musavir.PanelAsync()).Single().Status!.Payrolls.Select(p => p.Month);

        (await BekleyenAsync()).Should().Equal(Ekim, Kasim);

        await new Bordrolar(new Kapanislar(new(new(yetkili.Kapanis.Izin with { Token = musavir.Token })))).OnaylaAsync("2026-11");

        (await BekleyenAsync()).Should().Equal(Ekim);
    }

    /// <summary>Kanuni tutarı kayıtlı olmayan eski ay hiçbir zaman onaylanamaz; panelde sonsuza dek beklemez.</summary>
    [Fact]
    public async Task KanuniTutariOlmayanEskiAy_BordroBekleyenSayilmaz()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var yetkili = await Kapanislar.HazirAsync(fikstur);
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, musavir.Eposta);
        await yetkili.KapatAsync("2025-12");
        await yetkili.KapatAsync();

        (await musavir.PanelAsync()).Single().Status!.Payrolls.Select(p => p.Month).Should().Equal(Kasim);
    }

    /// <summary>İlk kapanışı geri açılan firmadan sonraki aylar yine beklenir.</summary>
    [Fact]
    public async Task IlkKapanisGeriAcilinca_AradakiAylarListedenDusmez()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var yetkili = await Kapanislar.HazirAsync(fikstur);
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, musavir.Eposta);
        await yetkili.GeriAcAsync(await yetkili.KapatAsync("2026-09"), "2026-09");

        (await musavir.PanelAsync()).Single().Status!.Months.Should().Equal(
            new AwaitedMonth(new DateOnly(2026, 9, 1), IsReopened: true), new AwaitedMonth(Ekim, false), new AwaitedMonth(Kasim, false));
    }

    /// <summary>Kasımda çalışıp ayrılan, aralıkta dönen kişinin kasımı da kapatılmayı bekler.</summary>
    [Fact]
    public async Task OncekiCalismaDonemi_AyiBekletir()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var yetkili = await Kapanislar.HazirAsync(fikstur);
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, musavir.Eposta);
        await yetkili.CikipDonsunAsync("2026-11-20", "2026-12-07");

        (await musavir.PanelAsync()).Single().Status!.Months.Should().Equal(new AwaitedMonth(Kasim, false));
    }

    /// <summary>İlk kapanıştan sonra atlanan ay beklenir; kimsenin çalışmadığı ay kapatılamadığı için beklenmez.</summary>
    [Fact]
    public async Task AtlananAyBeklenir_KimseninCalismadigiAyBeklenmez()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var yetkili = await Kapanislar.HazirAsync(fikstur);
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, musavir.Eposta);
        await yetkili.KapatAsync("2026-09");
        await yetkili.KapatAsync("2026-11");
        var bos = await musavir.FirmaAsync("Boşalan");
        await musavir.PersonelAsync(bos, cikis: "2026-10-31");

        var panel = await musavir.PanelAsync();

        panel.Single(f => f.Id == yetkili.Izin.Firma.Id).Status!.Months.Should().Equal(new AwaitedMonth(Ekim, false));
        panel.Single(f => f.Id == bos.Id).Status!.Months.Should().BeEmpty();
    }

    [Fact]
    public async Task OkunamayanFirma_ListeyiDusurmez_SondaDurumsuzGorunur()
    {
        var musavir = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);
        var kapali = await musavir.FirmaAsync("A Kapalı");
        var acik = await musavir.FirmaAsync("B Açık");
        await TestSunucusu.CalistirAsync("master", $"ALTER DATABASE [{kapali.DatabaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE");

        var panel = await musavir.PanelAsync();
        await TestSunucusu.CalistirAsync("master", $"ALTER DATABASE [{kapali.DatabaseName}] SET ONLINE");

        panel.Select(f => f.Id).Should().Equal(acik.Id, kapali.Id);
        panel[0].Status.Should().NotBeNull();
        panel[1].Status.Should().BeNull();
    }

    /// <summary>Çalışanın ve iki adımlı girişi kurmamış kişinin eline hiçbir firmanın durumu geçmez.</summary>
    [Fact]
    public async Task Calisan_VeKodsuzKisi_PaneliOkuyamaz()
    {
        var yetkili = await Kapanislar.HazirAsync(fikstur);
        var calisan = await new Bordrolar(yetkili).CalisanAsync();
        var kisi = await Hatirlatmalar.KisiAsync(fikstur, _uygulama);

        (await (kisi with { Token = calisan.Token }).PanelAsync()).Should().BeEmpty();
        (await (kisi with { Token = calisan.Token }).BakDeneAsync(yetkili.Izin.Firma)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var kodsuz = await fikstur.Kimlik.KisiAsync();
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, kodsuz);
        var oturum = await fikstur.Kimlik.GirisAsync(kodsuz);
        (await (kisi with { Token = oturum.AccessToken }).PanelDeneAsync()).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
