using System.Net;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Bordro;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kapanis;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using static Ekipzen.Tests.Integration.Hatirlatma.Hatirlatmalar;

namespace Ekipzen.Tests.Integration.Hatirlatma;

/// <summary>
/// Kimse bir şeye basmadan giden hatırlatmalar: hangi gün, kime, bir kez. Günler isteğin <c>gun</c> bilgisiyle ilerletilir. Bütün
/// firmalara bakıldığı için denemeler yalnız kendi kişilerinin kutusuna bakar. Kişiler uydurmadır.
/// </summary>
public sealed class KendiligindenHatirlatmaTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>, IAsyncLifetime
{
    private WebApplicationFactory<Program> _uygulama = null!;

    public Task InitializeAsync()
    {
        _uygulama = SabitSaatli(fikstur);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _uygulama.DisposeAsync();

    /// <summary>
    /// Kabul ölçütü: aynı güne düşenler tek e-postada, firmaya kendi günlerinde gider. Kapanmayan ay ve eksik belge haftada bir,
    /// süresi yaklaşan belge kendi günlerinde bir kez.
    /// </summary>
    [Fact]
    public async Task HerGunGelenIstek_DogruGunTekIletiYollar()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        var personel = await musavir.PersonelAsync(firma, "Zeynep");
        await musavir.BelgeAsync(firma, personel, "work_permit", new DateOnly(2027, 1, 10));
        await musavir.BelgeAsync(firma, personel, "disability_report", new DateOnly(2027, 1, 28));

        var gidenler = new Dictionary<string, string>();
        for (var gun = Bugun; gun <= new DateOnly(2027, 1, 14); gun = gun.AddDays(1))
        {
            var once = musavir.Iletiler(yetkili).Count;
            await musavir.TetikleAsync($"{gun:yyyy-MM-dd}");
            await musavir.TetikleAsync($"{gun:yyyy-MM-dd}");
            var yeni = musavir.Iletiler(yetkili).Skip(once).ToList();
            yeni.Should().HaveCountLessThanOrEqualTo(1, $"{gun} günü yinelenen istek ikinci ileti çıkarmaz");
            gidenler.Add($"{gun:dd.MM}", string.Join('+', yeni.SelectMany(ileti => Bolumler(ileti.Body))));
        }

        gidenler.Where(g => g.Value.Length > 0).Should().Equal(new Dictionary<string, string>
        {
            ["29.12"] = "Kasım 2026+Yaklaşan+Eksik",
            ["01.01"] = "Aralık 2026",
            ["03.01"] = "Yaklaşan",
            ["05.01"] = "Eksik",
            ["08.01"] = "Aralık 2026",
            ["11.01"] = "Dolan",
            ["12.01"] = "Eksik",
        });

        var ilk = musavir.Iletiler(yetkili)[0];
        ilk.Subject.Should().Be("Çınar Ltd.: Ekipzen'de bekleyen işler");
        ilk.Body.Should().Contain("- Zeynep Kişi: Çalışma izni (yabancı personel) (son tarihi 10.01.2027)")
            .And.Contain("adı burada yazılmayan bir belge (son tarihi 28.").And.NotContain("Engelli")
            .And.EndWith("\nBu hatırlatmayı Ekipzen kendiliğinden gönderdi.\n"
                + "Hangi hatırlatmaların gideceğini mali müşaviriniz seçer: Mehmet Kaya\n");
        musavir.KendiIletileri().Should().OnlyContain(ileti => !ileti.Body.Contains("Zeynep"));
    }

    /// <summary>İstek günlerce gelmezse birikenler tek iletide gider, sonraki hafta o günden sayılır.</summary>
    [Fact]
    public async Task IstekGelmeyenGunler_TekIletideToplanir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);

        foreach (var gun in new[] { "2026-12-29", "2027-01-24", "2027-01-25", "2027-01-30", "2027-01-31" })
        {
            await musavir.TetikleAsync(gun);
        }

        musavir.Iletiler(yetkili).Select(i => string.Join('+', Bolumler(i.Body)))
            .Should().Equal("Kasım 2026+Eksik", "Aralık 2026+Eksik", "Aralık 2026+Eksik");
    }

    /// <summary>Firma ayı kapatınca hatırlatma durur, müşavire bordro onayı düşer; onaylayınca o da durur.</summary>
    [Fact]
    public async Task AyKapaninca_MusavireBordroOnayi_OnaylaninsaDurur()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var bordro = await Bordrolar.HazirAsync(fikstur);
        var yetkili = bordro.Kapanis.Uygulamada(_uygulama);
        var firma = yetkili.Izin.Firma;
        await fikstur.MusavirYapAsync(firma.Id, musavir.Eposta);
        await musavir.SecAsync(ReminderCategories.MissingDocuments, acik: false);

        await musavir.TetikleAsync("2026-12-28");
        musavir.KendiIletileri().Should().BeEmpty("ay daha kapanmadı");

        await yetkili.KapatAsync();
        foreach (var gun in new[] { "2026-12-29", "2026-12-30", "2027-01-04", "2027-01-05" })
        {
            await musavir.TetikleAsync(gun);
        }

        var iletiler = musavir.KendiIletileri();
        iletiler.Should().HaveCount(2, "kapandığı gün ve bir hafta sonra");
        iletiler[0].Body.Should().Contain($"Bordro onayınızı bekleyen aylar:\n- {FirmaFiksturu.FirmaAdi}: Kasım 2026\n")
            .And.Contain("\nhttps://ekipzen.test/app/musavir-paneli\n").And.Contain("\nhttps://ekipzen.test/app/hatirlatmalar\n")
            .And.NotContainAny("Ayşe", "TL", "45.000", "belge");

        var musavirGozu = new Bordrolar(new Kapanislar(new(new(yetkili.Izin with { Token = musavir.Token }))));
        await musavirGozu.OnaylaAsync();
        await musavir.TetikleAsync("2027-01-20");
        musavir.KendiIletileri().Should().HaveCount(2);
    }

    /// <summary>Haftası dolmadan kapanan yeni ay beklemez. Müşavir kendi hatırlatmasını kapatınca haftası dolsa da gitmez.</summary>
    [Fact]
    public async Task YeniKapananAy_HaftayiBeklemez()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var yetkili = (await Bordrolar.HazirAsync(fikstur, Bordrolar.Ekim)).Kapanis.Uygulamada(_uygulama);
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, musavir.Eposta);
        await yetkili.KapatAsync("2026-10");
        await musavir.TetikleAsync("2026-12-28");

        await yetkili.KapatAsync("2026-11");
        await musavir.TetikleAsync("2026-12-29");

        await musavir.SecAsync(ReminderCategories.PayrollApproval, acik: false, yetkili.Izin.Firma);
        await musavir.TetikleAsync("2027-01-05");

        musavir.KendiIletileri().Select(i => i.Body.Split('\n').Single(s => s.StartsWith("- ")))
            .Should().Equal($"- {FirmaFiksturu.FirmaAdi}: Ekim 2026", $"- {FirmaFiksturu.FirmaAdi}: Ekim 2026, Kasım 2026");
    }

    /// <summary>Kanuni tutarları olmayan ayı müşavir onaylayamaz; yapamayacağı iş ona hatırlatılmaz.</summary>
    [Fact]
    public async Task HesaplanamayanAy_MusavireHatirlatilmaz()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var yetkili = (await Bordrolar.HazirAsync(fikstur)).Kapanis.Uygulamada(_uygulama);
        await fikstur.MusavirYapAsync(yetkili.Izin.Firma.Id, musavir.Eposta);

        await yetkili.KapatAsync("2025-11");
        await musavir.TetikleAsync("2026-12-28");
        musavir.KendiIletileri().Should().BeEmpty();

        await yetkili.KapatAsync();
        await musavir.TetikleAsync("2026-12-29");
        musavir.KendiIletileri().Single().Body.Should().Contain("Kasım 2026").And.NotContain("2025");
    }

    /// <summary>
    /// Kabul ölçütü: kapatılan tür hiç gitmez. Genelde kapatılan bütün firmalarda, tek firmada kapatılan yalnız orada; açılınca yine
    /// gider.
    /// </summary>
    [Fact]
    public async Task KapatilanTur_Gitmez_AcilincaGider()
    {
        var (musavir, bir, birinci) = await HazirAsync();
        var ikinci = await fikstur.Kimlik.KisiAsync();
        var iki = await musavir.FirmaAsync("Defne A.Ş.", ikinci);
        foreach (var firma in new[] { bir, iki })
        {
            await musavir.BelgeAsync(firma, await musavir.PersonelAsync(firma), "work_permit", new DateOnly(2027, 1, 10));
        }

        await musavir.SecAsync(ReminderCategories.MissingDocuments, acik: false);
        await musavir.SecAsync(ReminderCategories.DocumentExpiry, acik: false, iki);
        await musavir.SecAsync(ReminderCategories.MonthClosing, acik: false, bir);
        await musavir.TetikleAsync("2026-12-29");

        Son(musavir, birinci).Should().Equal("Yaklaşan");
        Son(musavir, ikinci).Should().Equal("Kasım 2026");

        await musavir.SecAsync(ReminderCategories.MissingDocuments, acik: true);
        await musavir.SecAsync(ReminderCategories.DocumentExpiry, acik: true, iki);
        await musavir.TetikleAsync("2026-12-30");

        Son(musavir, birinci).Should().Equal("Eksik");
        Son(musavir, ikinci).Should().Equal("Yaklaşan", "Eksik");
    }

    /// <summary>İki müşavirli firmada birinin kapattığı firmaya gitmez; firma iki kez de hatırlatılmaz. Erişimi biten müşavirin sözü geçmez.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IkiMusavir_BiriKapattiysaGitmez_FirmaTekIletiAlir(bool ilkiKapatir)
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        var oteki = await KisiAsync(fikstur, _uygulama);
        (await fikstur.ErisimAcAsync(firma.Id, oteki.Eposta, "Advisor", FirmaFiksturu.OnayVeren, "2026-12-24")).EnsureSuccessStatusCode();
        await musavir.PersonelAsync(firma);

        var kapatan = ilkiKapatir ? musavir : oteki;
        await kapatan.SecAsync(ReminderCategories.MonthClosing, acik: false);
        await musavir.TetikleAsync("2026-12-29");
        musavir.Iletiler(yetkili).Should().ContainSingle();
        Son(musavir, yetkili).Should().Equal("Eksik");

        await fikstur.KapatAsync(firma.Id, kapatan.Eposta);
        await musavir.TetikleAsync("2026-12-30");
        Son(musavir, yetkili).Should().Equal("Kasım 2026");
    }

    /// <summary>Müşaviri olmayan firmada kapatabilecek kimse yoktur: yalnız belge süresi gider, imzada müşavir yazmaz.</summary>
    [Fact]
    public async Task MusaviriOlmayanFirma_YalnizBelgeSuresiAlir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.BelgeAsync(firma, await musavir.PersonelAsync(firma), "work_permit", new DateOnly(2027, 1, 10));
        await fikstur.KapatAsync(firma.Id, musavir.Eposta);

        await musavir.TetikleAsync("2026-12-29");

        Son(musavir, yetkili).Should().Equal("Yaklaşan");
        musavir.Iletiler(yetkili)[^1].Body.Should().EndWith("\nBu hatırlatmayı Ekipzen kendiliğinden gönderdi.\n");
        musavir.KendiIletileri().Should().BeEmpty();
    }

    /// <summary>Davetini kabul etmemiş müşavirin adresi doğrulanmamıştır: kendi iletisi gitmez, seçimi olmadığı için firmayı da durdurmaz.</summary>
    [Fact]
    public async Task DavetiniKabulEtmeyenMusavir_IletiAlmaz()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.BelgeAsync(firma, await musavir.PersonelAsync(firma), "work_permit", new DateOnly(2027, 1, 10));
        var davetli = KimlikFiksturu.YeniEposta();
        (await fikstur.ErisimAcAsync(firma.Id, davetli, "Advisor", FirmaFiksturu.OnayVeren, "2026-12-24")).EnsureSuccessStatusCode();
        await musavir.TetikleAsync("2026-12-29");

        fikstur.Kimlik.Epostalar(davetli).Should().ContainSingle("yalnız davetin kendisi gitti");
        musavir.KendiIletileri().Should().ContainSingle();
        musavir.Iletiler(yetkili).Should().ContainSingle();
    }

    /// <summary>
    /// Yerelde ileri bir gün denendikten sonra gerçek güne dönülünce haftalık hatırlatmalar gider; son tarihe daha yakınken haber
    /// verilmiş belge ise daha erken basamağıyla yeniden gitmez.
    /// </summary>
    [Fact]
    public async Task IleriGunDenendiktenSonra_GercekGunCalisir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.BelgeAsync(firma, await musavir.PersonelAsync(firma), "work_permit", new DateOnly(2027, 1, 10));

        await musavir.TetikleAsync("2027-01-04");
        Son(musavir, yetkili).Should().Equal("Aralık 2026", "Yaklaşan", "Eksik");

        await musavir.TetikleAsync("2026-12-29");
        Son(musavir, yetkili).Should().Equal("Kasım 2026", "Eksik");
    }

    /// <summary>Elle giden e-posta haftayı yeniden başlatır. WhatsApp başlatmaz: gidip gitmediği bilinmez.</summary>
    [Theory]
    [InlineData(ReminderChannel.Email, false)]
    [InlineData(ReminderChannel.WhatsApp, true)]
    public async Task ElleHatirlatma_YalnizEpostaysaHaftayiBaslatir(ReminderChannel yol, bool yineGider)
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        await musavir.NumaraYazAsync(firma);
        await musavir.TetikleAsync("2026-12-23");
        await musavir.HatirlatAsync(firma, yol);
        var once = musavir.Iletiler(yetkili).Count;

        await musavir.TetikleAsync("2026-12-30");
        musavir.Iletiler(yetkili).Count.Should().Be(once + (yineGider ? 1 : 0));

        await musavir.TetikleAsync("2027-01-05");
        Son(musavir, yetkili).Should().Equal(yineGider ? ["Aralık 2026"] : ["Aralık 2026", "Eksik"]);
    }

    /// <summary>Kendiliğinden giden ileti panelde "son hatırlatma" olur; ekranı ondan önce açmış müşavir görmeden yenisini yollayamaz.</summary>
    [Fact]
    public async Task KendiligindenGiden_PaneldeGorunur_EskiEkrandanElleGonderilmez()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var ikinci = await fikstur.Kimlik.KisiAsync();
        (await fikstur.ErisimAcAsync(firma.Id, ikinci, "CompanyAdmin")).EnsureSuccessStatusCode();
        var eski = (await musavir.BakAsync(firma)).Email.Fingerprint;

        await musavir.TetikleAsync("2026-12-29");

        (await musavir.HatirlatDeneAsync(firma, eski)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await musavir.PanelAsync()).Single().Status!.LastReminder.Should().Be(
            new ReminderDto(new DateTime(2026, 12, 29, 9, 0, 0, DateTimeKind.Utc), null, Recipients: 2, EmailsSent: 2, EmailsFailed: 0, HasWhatsApp: false));
        musavir.Iletiler(ikinci).Select(i => i.Body).Should().Equal(musavir.Iletiler(yetkili)[0].Body);

        (await musavir.HatirlatAsync(firma)).Reminder.EmailsSent.Should().Be(2, "gördükten sonra bilerek hatırlatabilir");
        (await musavir.PanelAsync()).Single().Status!.LastReminder!.RemindedBy.Should().Be("Mehmet Kaya");
    }

    /// <summary>İleti ad taşır: gönderim sürerken erişimi kapatılan yetkili onu almaz.</summary>
    [Fact]
    public async Task GonderimSurerkenErisimiKapanan_Almaz()
    {
        var (musavir, firma, bir) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var iki = await fikstur.Kimlik.KisiAsync();
        (await fikstur.ErisimAcAsync(firma.Id, iki, "CompanyAdmin")).EnsureSuccessStatusCode();
        string? ilk = null;
        await using var yavas = Epostali(fikstur, async ileti =>
        {
            if ((ileti.To == bir || ileti.To == iki) && ilk is null)
            {
                ilk = ileti.To;
                await fikstur.KapatAsync(firma.Id, ilk == bir ? iki : bir);
            }
        });

        (await TetikleAsync(yavas, "2026-12-29")).Completed.Should().BeFalse();

        musavir.Iletiler(ilk!).Should().ContainSingle();
        musavir.Iletiler(ilk == bir ? iki : bir).Should().BeEmpty();
    }

    /// <summary>Kesin gitmeyen ileti aynı gün yinelenir, geçmişte tek satır kalır; ertesi güne kalırsa yeni satır açılır.</summary>
    [Fact]
    public async Task KesinGitmeyen_AyniGunYenidenDenenir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.BelgeAsync(firma, await musavir.PersonelAsync(firma), "work_permit", new DateOnly(2027, 1, 10));
        await using var bozuk = Epostali(fikstur, ileti =>
            ileti.To == yetkili ? throw new EmailNotSentException(new TimeoutException()) : Task.CompletedTask);

        (await TetikleAsync(bozuk, "2026-12-28")).EmailsFailed.Should().Be(1);
        (await TetikleAsync(bozuk, "2026-12-29")).EmailsFailed.Should().Be(1);
        await musavir.TetikleAsync("2026-12-29");

        Son(musavir, yetkili).Should().Equal("Kasım 2026", "Yaklaşan", "Eksik");
        musavir.Iletiler(yetkili).Should().ContainSingle();
        var gecmis = (await musavir.AyarlarAsync()).History.Where(h => h.IsToCompany).Select(h => h.Reminder).ToList();
        gecmis.Select(g => (g.EmailsSent, g.EmailsFailed)).Should().Equal((1, 0), (0, 1));
    }

    /// <summary>Yayında günü kimse seçemez: hatırlatmalar yalnız gerçek gününde gider.</summary>
    [Fact]
    public async Task Gun_YalnizGelistirmeOrtamindaSecilir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        await using var yayin = SabitSaatli(fikstur, s => s.AddSingleton<IHostEnvironment>(
            new HostingEnvironment { EnvironmentName = Environments.Production }));

        (await TetikleDeneAsync(yayin, "2027-01-15")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        musavir.Iletiler(yetkili).Should().BeEmpty();

        (await TetikleDeneAsync(yayin, string.Empty)).StatusCode.Should().Be(HttpStatusCode.OK);
        musavir.Iletiler(yetkili).Should().ContainSingle();
    }

    /// <summary>İletide hangi bölümlerin olduğu, yazıldığı sırayla.</summary>
    private static IEnumerable<string> Bolumler(string metin) =>
        from satir in metin.Split('\n')
        let bolum = satir switch
        {
            _ when satir.StartsWith("Kapatılacak ay: ", StringComparison.Ordinal) => satir["Kapatılacak ay: ".Length..],
            "Süresi dolan belgeler:" => "Dolan",
            "Süresi yaklaşan belgeler:" => "Yaklaşan",
            "Eksik belgeler:" => "Eksik",
            _ => null,
        }
        where bolum is not null
        select bolum;

    private static IEnumerable<string> Son(Hatirlatmalar musavir, string eposta) => Bolumler(musavir.Iletiler(eposta)[^1].Body);

    /// <summary>Müşavir, girişini yapmış tek yetkilisi olan bir firma ve o yetkilinin adresi.</summary>
    private async Task<(Hatirlatmalar Musavir, Tenant Firma, string Yetkili)> HazirAsync()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var yetkili = await fikstur.Kimlik.KisiAsync();
        return (musavir, await musavir.FirmaAsync(yetkili: yetkili), yetkili);
    }
}
