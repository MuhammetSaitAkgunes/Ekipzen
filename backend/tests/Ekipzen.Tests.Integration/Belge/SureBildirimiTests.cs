using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Expiry;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Email;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Belge;

/// <summary>
/// Süresi yaklaşan ve geçen belgeler: ekranın okuduğu liste ve operatörün başlattığı e-posta. Gönderimin ortak kuralları da
/// (yarıda kalma, yineleme, hata) burada denenir; öteki türler <c>KendiligindenHatirlatmaTests</c> içindedir. İstek bütün firmalara
/// baktığı için her deneme kendi platformunda koşar. Kişiler ve belgeler uydurmadır.
/// </summary>
public sealed class SureBildirimiTests : IAsyncLifetime
{
    private const string Liste = "/api/firmalar/belge-sureleri";
    private const string Gonder = "/api/operator/hatirlatmalar";
    private const string KayitYazma = "INTO [SentReminders]";

    private readonly FirmaFiksturu _fikstur = new();

    private DateOnly Bugun => _fikstur.Kimlik.Saat.TodayInTurkey();

    public Task InitializeAsync() => _fikstur.InitializeAsync();

    public Task DisposeAsync() => _fikstur.DisposeAsync();

    /// <summary>Kabul ölçütü baştan sona: yüklenir, ekranda görünür, ileti bir kez gider, öteki firma etkilenmez.</summary>
    [Fact]
    public async Task YuklenenBelge_EkrandaGorunur_IletisiBirKezGider_OtekiFirmayaUlasmaz()
    {
        var eposta = await KisiAsync();
        var oteki = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync("Çınar Ltd.", eposta);
        await _fikstur.KuruluFirmaAsync("Öteki A.Ş.", oteki);
        var token = await TokenAsync(eposta);
        var personel = await PersonelAsync(firma, "Uydurma", "Kişi");
        await YukleAsync(firma, personel, token, "health_report", Bugun.AddDays(10));

        var liste = await ListeAsync(token);
        liste.WarningDays.Should().Be(30);
        liste.Companies.Should().Equal(new ExpiryCompanyDto(firma.Id, "Çınar Ltd.", Available: true));
        liste.Documents.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            CompanyId = firma.Id,
            CompanyName = "Çınar Ltd.",
            EmployeeId = personel,
            EmployeeName = "Uydurma Kişi",
            TypeName = "Sağlık raporu (işe giriş ve periyodik)",
            ExpiresOn = Bugun.AddDays(10),
            DaysLeft = 10,
        });
        (await ListeAsync(await TokenAsync(oteki))).Documents.Should().BeEmpty();

        var ilk = await GonderAsync();
        var ikinci = await GonderAsync();

        (ilk.Completed, ilk.EmailsSent, ilk.EmailsFailed).Should().Be((true, 1, 0));
        ilk.Companies.Should().HaveCount(2).And.OnlyContain(f => f.Outcome == ReminderOutcome.Checked && f.Reason == null);
        (ikinci.Completed, ikinci.EmailsSent).Should().Be((true, 0));
        var ileti = Iletiler(eposta).Should().ContainSingle().Which;
        ileti.Subject.Should().Be("Çınar Ltd.: Ekipzen'de bekleyen işler");
        ileti.Body.Should().Contain(
                $"\nSüresi yaklaşan belgeler:\n- Uydurma Kişi: Sağlık raporu (işe giriş ve periyodik) (son tarihi {Bugun.AddDays(10):d.MM.yyyy})\n")
            .And.NotContain("Süresi dolan").And.Contain($"\nhttps://ekipzen.test/app/f/{firma.Id}\n");
        Iletiler(oteki).Should().BeEmpty();
    }

    /// <summary>İleti firmanın bütün personeline ilişkindir; çalışan girişi olana gitmez.</summary>
    [Fact]
    public async Task CalisanErisimiOlana_IletiGitmez()
    {
        var yetkili = await KisiAsync();
        var calisan = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync("Çınar Ltd.", yetkili);
        var personel = await PersonelAsync(firma, "Uydurma", "Kişi");
        await YukleAsync(firma, personel, await TokenAsync(yetkili), "health_report", Bugun.AddDays(10));
        await using (var platform = _fikstur.Kimlik.Veritabani.YeniBaglam())
        {
            var kimlikler = await platform.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            platform.Add(TenantAccess.ForEmployee(kimlikler[calisan], firma.Id, personel, DateTime.UtcNow, kimlikler[yetkili]));
            await platform.SaveChangesAsync();
        }

        await GonderAsync();

        Iletiler(yetkili).Should().ContainSingle();
        Iletiler(calisan).Should().BeEmpty();
    }

    /// <summary>İstek her gün gelir; kişi 30 gün kala, 7 gün kala ve son tarih geçince birer kez haber alır.</summary>
    [Fact]
    public async Task HerGunGelenIstekte_YalnizUcKezHaberVerilir()
    {
        var eposta = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: eposta);
        await BelgeAsync(firma, await PersonelAsync(firma), "health_report", 32);

        var gidenGunler = new List<int>();
        for (var kalan = 32; kalan >= -3; kalan--)
        {
            var sonuc = await GonderAsync();
            sonuc.Completed.Should().BeTrue("haber verilmiş belge yeniden denenip veritabanına takılmamalı");
            if (sonuc.EmailsSent > 0)
            {
                gidenGunler.Add(kalan);
            }

            _fikstur.Kimlik.Saat.IleriAl(TimeSpan.FromDays(1));
        }

        gidenGunler.Should().Equal(30, 7, -1);
        Iletiler(eposta).Should().HaveCount(3);
        Iletiler(eposta)[^1].Body.Should().Contain("Süresi dolan belgeler:").And.NotContain("Süresi yaklaşan");
    }

    /// <summary>Tetikleyici günlerce çalışmadıysa atlanan basamak kaybolmaz, birikip birkaç ileti de olmaz.</summary>
    [Fact]
    public async Task IstekGunlerceGelmediyse_VarilanBasamakBirKezBildirilir()
    {
        var eposta = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: eposta);
        await BelgeAsync(firma, await PersonelAsync(firma), "health_report", 40);

        _fikstur.Kimlik.Saat.IleriAl(TimeSpan.FromDays(37));
        (await GonderAsync()).EmailsSent.Should().Be(1);
        (await GonderAsync()).EmailsSent.Should().Be(0);

        Iletiler(eposta).Should().ContainSingle();
    }

    [Fact]
    public async Task Musavir_ButunFirmalariTekIletideVeTekListedeGorur()
    {
        var musavir = await KisiAsync();
        var yetkili = await KisiAsync();
        var a = await _fikstur.KuruluFirmaAsync("A Ltd.", yetkili);
        var b = await _fikstur.KuruluFirmaAsync("B Ltd.");
        var c = await _fikstur.KuruluFirmaAsync("Yetkisiz Ltd.");
        await _fikstur.MusavirYapAsync(a.Id, musavir);
        await _fikstur.MusavirYapAsync(b.Id, musavir);
        await BelgeAsync(a, await PersonelAsync(a, "Ali"), "health_report", 20);
        await BelgeAsync(b, await PersonelAsync(b, "Veli"), "work_permit", 5);
        await BelgeAsync(b, await PersonelAsync(b, "Can"), "safety_training", -40);
        await BelgeAsync(c, await PersonelAsync(c, "Gizli"), "health_report", 1);

        (await ListeAsync(await TokenAsync(musavir))).Documents
            .Select(d => (d.CompanyId, d.EmployeeName, d.DaysLeft))
            .Should().Equal((b.Id, "Can Kişi", -40), (b.Id, "Veli Kişi", 5), (a.Id, "Ali Kişi", 20));

        (await GonderAsync()).EmailsSent.Should().Be(2, "B ve C'nin yetkilileri davetlerini kabul etmedi");
        Iletiler(musavir).Should().ContainSingle().Which.Body.Should()
            .Contain("Süresi yaklaşan: 2\n").And.Contain("Süresi geçen: 1\n").And.Contain("Firma sayısı: 2\n");
        Iletiler(yetkili).Should().ContainSingle().Which.Body.Should().Contain("- Ali Kişi: Sağlık raporu").And.NotContain("Veli");
    }

    /// <summary>11. adımın sözleşmesi: hangi belge sayılır, hangisi sayılmaz. Ekran ve e-posta aynı kurala bakar.</summary>
    [Fact]
    public async Task YalnizGecerliBelgelerSayilir()
    {
        var eposta = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: eposta);
        var calisan = await PersonelAsync(firma, "Çalışan");
        var ayrilan = await PersonelAsync(firma, "Ayrılan", ayrildi: true);
        await BelgeAsync(firma, ayrilan, "health_report", 3);
        await BelgeAsync(firma, calisan, "health_report", 4);
        await BelgeAsync(firma, calisan, "health_report", 400);
        await BelgeAsync(firma, calisan, "work_permit", 5, geriCekildi: true);

        // Eksik belge listesiyle aynı kural: sonradan yüklenen tarihsiz belge yenisidir, önceden yüklenen değildir.
        await BelgeAsync(firma, calisan, "driving_license", 2);
        await BelgeAsync(firma, calisan, "driving_license", null);
        await BelgeAsync(firma, calisan, "safety_training", null);
        var egitim = await BelgeAsync(firma, calisan, "safety_training", 5);
        await BelgeAsync(firma, calisan, "military_status", 31);

        // Yenisi geri çekilmişse eskisi hâlâ izlenir.
        var yeterlilik = await BelgeAsync(firma, calisan, "vocational_certificate", 6);
        await BelgeAsync(firma, calisan, "vocational_certificate", 500, geriCekildi: true);

        // Karışık türlerde ileri tarihli belge ötekinin yenisi sayılmaz.
        var diger = await BelgeAsync(firma, calisan, "other", 7);
        await BelgeAsync(firma, calisan, "other", 600);
        var baskasi = await BelgeAsync(firma, await PersonelAsync(firma, "Başkası"), "health_report", 8);

        (await ListeAsync(await TokenAsync(eposta))).Documents.Select(d => d.DocumentId)
            .Should().Equal(egitim, yeterlilik, diger, baskasi);
        await GonderAsync();
        await using var platform = _fikstur.Kimlik.Veritabani.YeniBaglam();
        (await platform.SentExpiryReminders.Select(h => h.DocumentId).ToListAsync())
            .Should().BeEquivalentTo([egitim, yeterlilik, diger, baskasi]);
        Iletiler(eposta).Should().ContainSingle();
    }

    [Fact]
    public async Task SonTarihDuzeltilirse_YeniTarihIcinYenidenHaberVerilir()
    {
        var eposta = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: eposta);
        var belge = await BelgeAsync(firma, await PersonelAsync(firma), "health_report", 5);
        await GonderAsync();

        await TestSunucusu.CalistirAsync(
            firma.DatabaseName, $"UPDATE EmployeeDocuments SET ExpiresOn = DATEADD(day, 1, ExpiresOn) WHERE Id = {belge}");

        (await GonderAsync()).EmailsSent.Should().Be(0, "firmaya aynı gün ikinci ileti gitmez");
        _fikstur.Kimlik.Saat.IleriAl(TimeSpan.FromDays(1));
        (await GonderAsync()).EmailsSent.Should().Be(1);
        (await GonderAsync()).EmailsSent.Should().Be(0);
    }

    [Fact]
    public async Task ErisimiKapatilanKisiye_Gitmez()
    {
        var (kapatilan, _, firma) = await IkiYetkiliAsync();
        await _fikstur.KapatAsync(firma.Id, kapatilan);

        (await GonderAsync()).EmailsSent.Should().Be(1);

        Iletiler(kapatilan).Should().BeEmpty();
    }

    /// <summary>Alıcılar firmalar okunduktan sonra sorulur; okuma sürerken kapatılan erişim de geçersizdir.</summary>
    [Fact]
    public async Task ErisimFirmalarOkunurkenKapanirsa_Gitmez()
    {
        var (kapatilan, _, firma) = await IkiYetkiliAsync();
        var durak = new Durak();
        await using var uygulama = _fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<TenantDbContext>(o =>
                o.AddInterceptors(new KomutuBekleten(durak, "FROM [EmployeeDocuments]"))));

        var gonderim = Task.Run(() => GonderAsync(uygulama));
        await durak.VarildiAsync();
        await _fikstur.KapatAsync(firma.Id, kapatilan);
        durak.Birak();

        (await gonderim).EmailsSent.Should().Be(1);
        Iletiler(kapatilan).Should().BeEmpty();
    }

    [Fact]
    public async Task DavetiniKabulEtmeyen_KabulEdinceHaberAlir()
    {
        var eposta = KimlikFiksturu.YeniEposta();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: eposta);
        await BelgeAsync(firma, await PersonelAsync(firma), "health_report", 5);

        (await GonderAsync()).EmailsSent.Should().Be(0);
        (await _fikstur.Kimlik.GonderAsync("/api/auth/accept-invite", new
        {
            email = eposta, token = _fikstur.Kimlik.DavetTokeni(eposta), password = KimlikFiksturu.Parola,
        })).EnsureSuccessStatusCode();

        (await GonderAsync()).EmailsSent.Should().Be(1);
        Iletiler(eposta).Should().ContainSingle();
    }

    /// <summary>Kapalı ve bakımdaki firma ötekileri durdurmaz; açılınca yalnız kendi haberi gider.</summary>
    [Fact]
    public async Task OkunamayanFirma_OtekileriDurdurmaz_AcilincaYalnizKalanGider()
    {
        var eposta = await KisiAsync();
        var kapali = await _fikstur.KuruluFirmaAsync("A Kapalı", eposta);
        var bakimda = await _fikstur.KuruluFirmaAsync("B Bakımda", eposta);
        var acik = await _fikstur.KuruluFirmaAsync("C Açık", eposta);
        foreach (var firma in new[] { kapali, bakimda, acik })
        {
            await BelgeAsync(firma, await PersonelAsync(firma), "health_report", 5);
        }

        var token = await TokenAsync(eposta);
        await _fikstur.DurumYazAsync(bakimda.Id, TenantStatus.Frozen);
        await TestSunucusu.CalistirAsync(
            "master", $"ALTER DATABASE [{kapali.DatabaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE");

        var ilk = await GonderAsync();
        var liste = await ListeAsync(token);

        await TestSunucusu.CalistirAsync("master", $"ALTER DATABASE [{kapali.DatabaseName}] SET ONLINE");
        await _fikstur.DurumYazAsync(bakimda.Id, TenantStatus.Active);
        await TamamlananaKadarGonderAsync();

        (ilk.Completed, ilk.EmailsSent, ilk.EmailsFailed).Should().Be((false, 1, 0));
        ilk.Companies.Select(f => f.Outcome).Should().Equal(
            ReminderOutcome.Failed, ReminderOutcome.Skipped, ReminderOutcome.Checked);
        ilk.Companies.Take(2).Should().OnlyContain(f => f.Reason != null && !f.Reason.Contains("Ekipzen"));
        liste.Companies.Select(f => f.Available).Should().Equal(false, false, true);
        liste.Documents.Should().ContainSingle().Which.CompanyId.Should().Be(acik.Id);
        Iletiler(eposta).Select(i => i.Subject.Split(':')[0]).Should().StartWith("C Açık").And.BeEquivalentTo("A Kapalı", "B Bakımda", "C Açık");
    }

    /// <summary>Gitmediği kesin olan ileti gitmiş sayılmaz, öteki kişi haberini alır; yinelenince yalnız eksik olan gider.</summary>
    [Fact]
    public async Task GitmeyenIleti_OtekileriDurdurmaz_YinelenirseYalnizOGider()
    {
        var (bir, iki, _) = await IkiYetkiliAsync();
        string? gitmeyen = null;
        await using var bozuk = Uygulama(outbox => new DenetlenenEposta(outbox, ileti =>
            (gitmeyen ??= ileti.To) == ileti.To
                ? throw new EmailNotSentException(new TimeoutException())
                : Task.CompletedTask));

        var ilk = await GonderAsync(bozuk);
        Iletiler(gitmeyen!).Should().BeEmpty();
        var ikinci = await GonderAsync();

        (ilk.Completed, ilk.EmailsSent, ilk.EmailsFailed).Should().Be((false, 1, 1));
        (ikinci.Completed, ikinci.EmailsSent, ikinci.EmailsFailed).Should().Be((true, 1, 0));
        Iletiler(bir).Should().ContainSingle();
        Iletiler(iki).Should().ContainSingle();
    }

    /// <summary>Sunucu yanıt vermeden kesilen ileti gitmiş olabilir: öteki kişiler alır, o kişiye ikinci kez gönderilmez.</summary>
    [Fact]
    public async Task SonucuBilinmeyenIleti_Yinelenmez_KacOlduguSoylenir()
    {
        var (bir, iki, _) = await IkiYetkiliAsync();
        string? belirsiz = null;
        await using var kopan = Uygulama(outbox => new DenetlenenEposta(outbox, ileti =>
            (belirsiz ??= ileti.To) == ileti.To ? throw new IOException() : Task.CompletedTask));

        var ilk = await GonderAsync(kopan);
        var ikinci = await GonderAsync();

        (ilk.Completed, ilk.EmailsSent, ilk.EmailsFailed, ilk.EmailsUnknown).Should().Be((true, 1, 0, 1));
        (ikinci.EmailsSent, ikinci.EmailsUnknown).Should().Be((0, 0));
        Iletiler(belirsiz!).Should().BeEmpty();
        Iletiler(belirsiz == bir ? iki : bir).Should().ContainSingle();
    }

    /// <summary>
    /// Haber verildiği yazılamayacaksa ileti hiç gitmez, yoksa her istekte yinelenirdi. Yazılamayan kayıt sıradaki
    /// kişininkiyle de yazılmaz, yoksa ilk kişi haberi almış sayılır ve atlanırdı.
    /// </summary>
    [Fact]
    public async Task KayitYazilamiyorsa_IletiGitmez_KisiSonraAlir()
    {
        var (bir, iki, _) = await IkiYetkiliAsync();
        var bozan = new KomutuDegistiren(KayitYazma, "SELECT 1/0", kez: 1);
        var gunluk = new Gunluk();
        await using var bozuk = _fikstur.Kimlik.YeniUygulama(servisler: s =>
        {
            s.AddSingleton<ILogEventSink>(gunluk);
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(bozan));
        });

        var ilk = await GonderAsync(bozuk);

        (ilk.Completed, ilk.EmailsSent, ilk.EmailsFailed).Should().Be((false, 1, 1));
        Iletiler(bir).Concat(Iletiler(iki)).Should().ContainSingle();
        gunluk.Olaylar.Select(o => o.RenderMessage()).Should().ContainSingle(y => y.StartsWith("Hatırlatmanın kaydı yazılamadı"))
            .Which.Should().Contain("DbUpdateException").And.EndWith("Sql=8134", "nedeni günlükten bulunabilmeli");
        (await GonderAsync()).EmailsSent.Should().Be(1);
        Iletiler(bir).Should().ContainSingle();
        Iletiler(iki).Should().ContainSingle();
    }

    /// <summary>Kaydı açılmış iletinin sonucu yazılamazsa kayıt "bilinmiyor" kalır ve ileti yinelenmez; yanıt da öyle söyler.</summary>
    [Fact]
    public async Task SonucYazilamazsa_BilinmiyorSayilir()
    {
        var eposta = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: eposta);
        await BelgeAsync(firma, await PersonelAsync(firma), "health_report", 5);
        await using var bozuk = _fikstur.Kimlik.YeniUygulama(servisler: s =>
        {
            s.AddSingleton<IEmailSender>(p => new DenetlenenEposta(
                ActivatorUtilities.CreateInstance<FileOutboxEmailSender>(p), _ => throw new EmailNotSentException(new TimeoutException())));
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(new KomutuDegistiren("UPDATE [SentReminders]", "SELECT 1/0")));
        });

        var ilk = await GonderAsync(bozuk);

        (ilk.Completed, ilk.EmailsSent, ilk.EmailsFailed, ilk.EmailsUnknown).Should().Be((true, 0, 0, 1));
        (await GonderAsync()).EmailsSent.Should().Be(0);
    }

    /// <summary>Dışarıdaki tetikleyici beklemeyi bırakırsa başlanmış kişi tamamlanır, kalanlar sonraki isteğe kalır.</summary>
    [Fact]
    public async Task IstekYaridaBirakilirsa_KimseIkiKezAlmaz_KimseAtlanmaz()
    {
        var (bir, iki, _) = await IkiYetkiliAsync();
        var durak = new Durak();
        await using var uygulama = Uygulama(outbox => new DenetlenenEposta(outbox, _ => durak.BekleAsync()));
        using var vazgec = new CancellationTokenSource();

        var birakilan = Task.Run(() => IsteAsync(uygulama, vazgec.Token));
        await durak.VarildiAsync();
        await vazgec.CancelAsync();
        durak.Birak();
        await ((Func<Task>)(() => birakilan)).Should().ThrowAsync<OperationCanceledException>();
        await KimlikFiksturu.OlanaKadarAsync(() => Iletiler(bir).Count + Iletiler(iki).Count == 1);

        // Bırakılan istek sunucuda bitene kadar kilit ondadır.
        await TamamlananaKadarGonderAsync();

        Iletiler(bir).Should().ContainSingle();
        Iletiler(iki).Should().ContainSingle();
    }

    /// <summary>
    /// Bir adres yavaş ve hatalı, tetikleyici de her seferinde o sırada vazgeçiyor. Sıra sabit olsaydı öteki kişiye hiç
    /// gelmezdi. Karışan sırada kırk istekte de gelmemesinin olasılığı trilyonda birdir.
    /// </summary>
    [Fact]
    public async Task HepAyniKisideBirakilanIstek_OtekiniAtlatmaz()
    {
        var (bir, iki, _) = await IkiYetkiliAsync();
        string? takilan = null;
        CancellationTokenSource vazgec = null!;
        await using var uygulama = Uygulama(outbox => new DenetlenenEposta(outbox, ileti =>
        {
            if ((takilan ??= ileti.To) != ileti.To)
            {
                return Task.CompletedTask;
            }

            vazgec.Cancel();
            throw new EmailNotSentException(new TimeoutException());
        }));

        for (var istek = 0; istek < 40 && Iletiler(bir).Count + Iletiler(iki).Count == 0; istek++)
        {
            using (vazgec = new CancellationTokenSource())
            {
                await using var kapsam = uygulama.Services.CreateAsyncScope();
                try
                {
                    await kapsam.ServiceProvider.GetRequiredService<IAutomaticReminderSender>().SendAsync(today: null, vazgec.Token);
                }
                catch (OperationCanceledException)
                {
                    // Bırakılan istek; sıradaki yeniden dener.
                }
            }
        }

        Iletiler(takilan == bir ? iki : bir).Should().ContainSingle();
        (await GonderAsync()).EmailsSent.Should().Be(1);
        Iletiler(takilan!).Should().ContainSingle();
    }

    [Fact]
    public async Task AyniAndaIkinciIstek_ArayaGiremez()
    {
        var (bir, iki, _) = await IkiYetkiliAsync();
        var durak = new Durak();
        await using var yavas = Uygulama(outbox => new DenetlenenEposta(outbox, _ => durak.BekleAsync()));

        var ilk = Task.Run(() => GonderAsync(yavas));
        await durak.VarildiAsync();
        var araya = await IsteAsync();
        durak.Birak();

        araya.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ilk).EmailsSent.Should().Be(2);
        (await GonderAsync()).EmailsSent.Should().Be(0);
        Iletiler(bir).Should().ContainSingle();
        Iletiler(iki).Should().ContainSingle();
    }

    /// <summary>
    /// Müşavire giden e-posta personel ve belge adı taşımaz, yetkiliye giden sağlığı anlatan belgenin adını yazmaz. Günlük en
    /// ayrıntılı düzeyde bile ne bunları ne alıcının adresini taşır; hata veren gönderimde de.
    /// </summary>
    [Fact]
    public async Task IletiVeGunluk_GereksizKisiBilgisiTasimaz()
    {
        var (bir, iki, firma) = await IkiYetkiliAsync();
        await BelgeAsync(firma, await PersonelAsync(firma, "Uydurmaad"), "disability_report", -3);
        var gunluk = new Gunluk();
        await using var uygulama = _fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s =>
            {
                s.AddSingleton<ILogEventSink>(gunluk);
                s.AddSingleton<IEmailSender>(p => new DenetlenenEposta(
                    ActivatorUtilities.CreateInstance<FileOutboxEmailSender>(p),
                    ileti => ileti.To == bir ? throw new InvalidOperationException(ileti.To + ileti.Body) : Task.CompletedTask));
            });

        (await GonderAsync(uygulama)).EmailsUnknown.Should().Be(1);
        (await _fikstur.Kimlik.GetirAsync(Liste, await TokenAsync(iki), uygulama)).EnsureSuccessStatusCode();

        string[] gizliler = ["Uydurmaad", "disability", "Engelli", "Sağlık", bir, iki];
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception).ToList();
        yazilanlar.Should().Contain(y => y.Contains("[SentExpiryReminders]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();
        var ileti = Iletiler(iki).Should().ContainSingle().Which;
        gizliler[..4].Should().NotContain(gizli => (ileti.Subject + ileti.Body).Contains(gizli));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("yanlis-anahtar-yanlis-anahtar-yanlis")]
    public async Task OperatorAnahtariOlmadan_Calismaz(string? anahtar) =>
        (await _fikstur.OperatorAsync(Gonder, new { }, anahtar)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    /// <summary>Ekran bu biçime göre yazılmıştır. Liste, firma uçlarıyla aynı denetimi ister.</summary>
    [Fact]
    public async Task Liste_SozlesilenBicimdedir_OturumVeIkiAdimliGirisIster()
    {
        var eposta = await KisiAsync();
        (await _fikstur.Kimlik.GetirAsync(Liste, null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _fikstur.Kimlik.GetirAsync(Liste, (await _fikstur.Kimlik.GirisAsync(eposta)).AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var firma = await _fikstur.KuruluFirmaAsync("Çınar Ltd.", eposta);
        var personel = await PersonelAsync(firma, "Ali");
        var belge = await BelgeAsync(firma, personel, "work_permit", -2);
        var yanit = await _fikstur.Kimlik.GetirAsync(Liste, await TokenAsync(eposta));

        var beklenen = $$"""
            {"warningDays":30,"companies":[{"id":{{firma.Id}},"name":"Çınar Ltd.","available":true}],
            "documents":[{"companyId":{{firma.Id}},"companyName":"Çınar Ltd.","documentId":{{belge}},
            "employeeId":{{personel}},"employeeName":"Ali Kişi","typeName":"Çalışma izni (yabancı personel)",
            "expiresOn":"{{Bugun.AddDays(-2):yyyy-MM-dd}}","daysLeft":-2}]}
            """;
        JsonElement.DeepEquals(
            await yanit.Content.ReadFromJsonAsync<JsonElement>(), JsonDocument.Parse(beklenen).RootElement)
            .Should().BeTrue(await yanit.Content.ReadAsStringAsync());
        yanit.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    private Task<string> KisiAsync() => _fikstur.Kimlik.KisiAsync();

    private async Task<string> TokenAsync(string eposta) =>
        (await _fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;

    /// <summary>Süresi yaklaşan tek belgesi olan bir firma ve oraya girebilen iki kişi.</summary>
    private async Task<(string Bir, string Iki, Tenant Firma)> IkiYetkiliAsync()
    {
        var bir = await KisiAsync();
        var iki = await KisiAsync();
        var firma = await _fikstur.KuruluFirmaAsync(eposta: bir);
        await _fikstur.MusavirYapAsync(firma.Id, iki);
        await BelgeAsync(firma, await PersonelAsync(firma), "health_report", 5);
        return (bir, iki, firma);
    }

    private async Task<int> PersonelAsync(Tenant firma, string ad = "Uydurma", string soyad = "Kişi", bool ayrildi = false)
    {
        var personel = new Employee
        {
            CreationRequestId = Guid.NewGuid(),
            FirstName = ad,
            LastName = soyad,
            HireDate = new DateOnly(2020, 1, 6),
            TerminationDate = ayrildi ? Bugun.AddDays(-1) : null,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = "deneme",
        };
        await EkleAsync(firma, personel);
        return personel.Id;
    }

    private async Task<int> BelgeAsync(Tenant firma, int personel, string tur, int? kalanGun, bool geriCekildi = false)
    {
        var belge = new EmployeeDocument
        {
            EmployeeId = personel,
            UploadRequestId = Guid.NewGuid(),
            TypeCode = tur,
            ExpiresOn = kalanGun is { } gun ? Bugun.AddDays(gun) : null,
            FileNameProtected = "deneme",
            FileId = Guid.NewGuid(),
            SizeBytes = 1,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = "deneme",
        };
        if (geriCekildi)
        {
            belge.Withdraw(DateTime.UtcNow, "deneme", "deneme");
        }

        await EkleAsync(firma, belge);
        return belge.Id;
    }

    private async Task EkleAsync(Tenant firma, object kayit)
    {
        await using var kapsam = await _fikstur.Kimlik.Uygulama.Services.GetRequiredService<TenantScopeFactory>()
            .OpenAsync(firma.Id, CancellationToken.None);
        var baglam = kapsam.ServiceProvider.GetRequiredService<TenantDbContext>();
        baglam.Add(kayit);
        await baglam.SaveChangesAsync();
    }

    private async Task YukleAsync(Tenant firma, int personel, string token, string tur, DateOnly sonTarih)
    {
        using var istemci = _fikstur.Kimlik.Uygulama.CreateClient();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var form = new MultipartFormDataContent
        {
            { new StringContent($"{Guid.NewGuid()}"), "requestId" },
            { new StringContent(tur), "type" },
            { new StringContent($"{sonTarih:yyyy-MM-dd}"), "expiresOn" },
            { new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.7 uydurma")), "file", "belge.pdf" },
        };
        var yanit = await istemci.PostAsync($"/api/firmalar/{firma.Id}/personel/{personel}/belgeler", form);
        yanit.IsSuccessStatusCode.Should().BeTrue(await yanit.Content.ReadAsStringAsync());
    }

    private async Task<ExpiringDocumentsDto> ListeAsync(string token)
    {
        var yanit = await _fikstur.Kimlik.GetirAsync(Liste, token);
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<ExpiringDocumentsDto>(FirmaFiksturu.Json))!;
    }

    private async Task<HttpResponseMessage> IsteAsync(
        WebApplicationFactory<Program>? uygulama = null, CancellationToken vazgec = default)
    {
        using var istemci = (uygulama ?? _fikstur.Kimlik.Uygulama).CreateClient();
        istemci.DefaultRequestHeaders.Add("X-Operator-Key", KimlikFiksturu.OperatorAnahtari);
        return await istemci.PostAsync(Gonder, content: null, vazgec);
    }

    private async Task<SendAutomaticRemindersResult> GonderAsync(WebApplicationFactory<Program>? uygulama = null) =>
        await OkuAsync(await IsteAsync(uygulama));

    /// <summary>
    /// Süren istek ve yeni açılan veritabanı (havuz, son bağlantı hatasını birkaç saniye saklar) geçene kadar yineler.
    /// </summary>
    private async Task TamamlananaKadarGonderAsync()
    {
        var son = DateTime.UtcNow.AddSeconds(45);
        while (await IsteAsync() is var yanit
            && (yanit.StatusCode == HttpStatusCode.Conflict || !(await OkuAsync(yanit)).Completed))
        {
            DateTime.UtcNow.Should().BeBefore(son);
            await Task.Delay(500);
        }
    }

    private static async Task<SendAutomaticRemindersResult> OkuAsync(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<SendAutomaticRemindersResult>(FirmaFiksturu.Json))!;
    }

    private WebApplicationFactory<Program> Uygulama(Func<IEmailSender, IEmailSender> eposta) =>
        _fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<IEmailSender>(p =>
            eposta(ActivatorUtilities.CreateInstance<FileOutboxEmailSender>(p))));

    private List<EmailMessage> Iletiler(string eposta) =>
        _fikstur.Kimlik.Epostalar(eposta).Where(ileti => ileti.Subject.Contains("bekleyen iş")).ToList();

    /// <summary>İletiyi, araya giren iş hata vermezse gerçek klasöre yazar.</summary>
    private sealed class DenetlenenEposta(IEmailSender asil, Func<EmailMessage, Task> araya) : IEmailSender
    {
        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            await araya(message);
            await asil.SendAsync(message, cancellationToken);
        }
    }
}
