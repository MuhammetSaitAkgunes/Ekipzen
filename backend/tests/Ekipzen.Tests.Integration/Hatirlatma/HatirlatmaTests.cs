using System.Net;
using System.Text.Json;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using MailKit.Net.Smtp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.Hatirlatma.Hatirlatmalar;

namespace Ekipzen.Tests.Integration.Hatirlatma;

/// <summary>
/// Müşavirin firmaya hatırlatması: e-posta gerçekten klasöre yazılır, WhatsApp yalnız bağlantı olarak döner. Hiçbir ileti dışarı
/// çıkmaz; kişiler ve numaralar uydurmadır.
/// </summary>
public sealed class HatirlatmaTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>, IAsyncLifetime
{
    private WebApplicationFactory<Program> _uygulama = null!;

    public Task InitializeAsync()
    {
        _uygulama = SabitSaatli(fikstur);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _uygulama.DisposeAsync();

    /// <summary>Kabul ölçütü: her düğme yalnız kendi yolundan hatırlatır, ikisinin metni aynıdır, panelde izi kalır.</summary>
    [Fact]
    public async Task Hatirlatma_YalnizIstenenYoldanGider_PaneldeGorunur()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        var personel = await musavir.PersonelAsync(firma, "Zeynep");
        await musavir.BelgeAsync(firma, personel, "driving_license", new DateOnly(2026, 12, 3));
        await musavir.NumaraYazAsync(firma);

        var bakilan = await musavir.BakAsync(firma);
        bakilan.ConcernsCompany.Should().BeTrue();
        bakilan.Email.Recipients.Should().Equal(new ReminderRecipientDto("Ayşe Yılmaz", yetkili));
        bakilan.Email.HasInvitedAdmin.Should().BeFalse();
        bakilan.WhatsApp.Should().BeEquivalentTo(new { bakilan.Email.Text, Omitted = 0, Number = "905320000001" });
        bakilan.LastReminder.Should().BeNull();

        var eposta = await musavir.HatirlatAsync(firma);

        var ileti = musavir.Iletiler(yetkili).Should().ContainSingle().Which;
        ileti.Subject.Should().StartWith("Çınar Ltd.");
        ileti.Body.Should().Be(bakilan.Email.Text).And.Contain("Kapatılacak ay: Kasım 2026\n")
            .And.Contain("- Zeynep Kişi: Sürücü belgesi (son tarihi 3.12.2026)\n")
            .And.Contain("- Zeynep Kişi: Kimlik fotokopisi, İş sözleşmesi")
            .And.Contain($"\nhttps://ekipzen.test/app/f/{firma.Id}\n").And.EndWith("\nMehmet Kaya\nMali müşaviriniz\n", "gönderen kişinin adı yazar");
        eposta.WhatsAppLink.Should().BeNull();
        eposta.Reminder.Should().BeEquivalentTo(new { Recipients = 1, EmailsSent = 1, EmailsFailed = 0, HasWhatsApp = false });
        eposta.Reminder.RemindedAtUtc.Should().Be(new DateTime(2026, 12, 29, 9, 0, 0)).And.BeIn(DateTimeKind.Utc);
        (await musavir.PanelAsync()).Single().Status!.LastReminder.Should().Be(eposta.Reminder);

        var whatsApp = await musavir.HatirlatAsync(firma, ReminderChannel.WhatsApp);

        whatsApp.WhatsAppLink.Should().StartWith("https://wa.me/905320000001?text=");
        Ac(whatsApp.WhatsAppLink!).Should().Be(ileti.Body);
        whatsApp.Reminder.Should().BeEquivalentTo(new { Recipients = 0, EmailsSent = 0, EmailsFailed = 0, HasWhatsApp = true });
        (await musavir.BakAsync(firma)).LastReminder.Should().Be(whatsApp.Reminder);
        musavir.Iletiler(yetkili).Should().ContainSingle("WhatsApp düğmesi e-posta göndermez");
        musavir.Iletiler(musavir.Eposta).Should().BeEmpty();
    }

    /// <summary>Kabul ölçütü: şifresiz giden metin TC, ücret, izin ve sağlığı anlatan belgenin adını taşımaz.</summary>
    [Fact]
    public async Task Metin_SaglikVeKimlikBilgisiTasimaz()
    {
        var (musavir, firma, _) = await HazirAsync();
        var personel = await musavir.PersonelAsync(firma);
        await musavir.BelgeAsync(firma, personel, "disability_report", new DateOnly(2026, 12, 1));
        await musavir.NumaraYazAsync(firma);

        var sonuc = await musavir.HatirlatAsync(firma, ReminderChannel.WhatsApp);

        Ac(sonuc.WhatsAppLink!).Should().Contain("adı burada yazılmayan bir belge").And.NotContainAny("Engelli", "disability", "TC", "ücret");
    }

    /// <summary>Yanıtı ulaşmayan istek yinelenir: ikinci e-posta gitmez.</summary>
    [Fact]
    public async Task AyniGonderimYinelenirse_EpostaBirKezGider()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var (ozet, gonderim) = ((await musavir.BakAsync(firma)).Email.Fingerprint, Guid.NewGuid());

        var ilk = await musavir.HatirlatDeneAsync(firma, ozet, gonderim);
        var ikinci = await musavir.HatirlatDeneAsync(firma, ozet, gonderim);

        ikinci.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ikinci.Content.ReadAsStringAsync()).Should().Be(await ilk.Content.ReadAsStringAsync());
        musavir.Iletiler(yetkili).Should().ContainSingle();
    }

    /// <summary>Yinelenen istek, müşavirin görmediği bir metni ya da numarayı WhatsApp'a taşımaz.</summary>
    [Fact]
    public async Task YinelenenGonderim_GorulmeyeniWhatsAppaTasimaz()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        await musavir.NumaraYazAsync(firma);
        var bakilan = await musavir.BakAsync(firma);
        var gonderim = Guid.NewGuid();
        Task<ReminderResultDto> GonderAsync() =>
            musavir.GonderAsync(firma, bakilan.WhatsApp.Fingerprint, gonderim, ReminderChannel.WhatsApp);
        var ilk = await GonderAsync();

        (await musavir.NumaraYazDeneAsync(firma, "0532 000 00 02", bakilan.WhatsApp.Version)).EnsureSuccessStatusCode();
        (await GonderAsync()).Should().Be(ilk with { WhatsAppLink = null }, "numara değişti");
        (await musavir.NumaraYazDeneAsync(firma, Numara, (await musavir.BakAsync(firma)).WhatsApp.Version)).EnsureSuccessStatusCode();
        (await GonderAsync()).Should().Be(ilk);

        await musavir.HatirlatAsync(firma);
        (await GonderAsync()).Should().Be(ilk with { WhatsAppLink = null }, "araya yeni bir hatırlatma girdi");

        bakilan = await musavir.BakAsync(firma);
        gonderim = Guid.NewGuid();
        ilk = await GonderAsync();
        await musavir.PersonelAsync(firma, "Sonradan");
        (await GonderAsync()).Should().Be(ilk with { WhatsAppLink = null }, "metin değişti");
        musavir.Iletiler(yetkili).Should().ContainSingle();
    }

    /// <summary>Tarayıcı kapansa da giden iletinin sonucu yazılır; yazılmasa firma ikinci kez hatırlatılırdı.</summary>
    [Fact]
    public async Task IstekBirakilirsa_SonucYineYazilir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var durak = new Durak();
        await using var yavas = Epostali(fikstur, _ => durak.BekleAsync());
        var ozet = (await musavir.BakAsync(firma)).Email.Fingerprint;
        using var iptal = new CancellationTokenSource();

        var istek = (musavir with { Uygulama = yavas }).HatirlatDeneAsync(firma, ozet, iptal: iptal.Token);
        await durak.VarildiAsync();
        await iptal.CancelAsync();
        durak.Birak();
        await istek.Awaiting(i => i).Should().ThrowAsync<OperationCanceledException>();

        (await musavir.BakAsync(firma)).LastReminder.Should().BeEquivalentTo(new { Recipients = 1, EmailsSent = 1, EmailsFailed = 0 });
        musavir.Iletiler(yetkili).Should().ContainSingle();
    }

    /// <summary>İki sekme ya da iki müşavir: ikincisi, ilkinin hatırlattığını görmeden gönderemez.</summary>
    [Fact]
    public async Task BaskasiHatirlattiysa_EskiEkrandanGonderilemez()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var oteki = await KisiAsync(fikstur, _uygulama);
        await fikstur.MusavirYapAsync(firma.Id, oteki.Eposta);
        var eski = (await oteki.BakAsync(firma)).Email.Fingerprint;
        await musavir.HatirlatAsync(firma);

        await CakisirAsync(oteki.HatirlatDeneAsync(firma, eski));
        musavir.Iletiler(yetkili).Should().ContainSingle();

        (await oteki.BakAsync(firma)).LastReminder.Should().NotBeNull();
        (await oteki.HatirlatAsync(firma)).Reminder.EmailsSent.Should().Be(1, "gördükten sonra bilerek yeniden hatırlatabilir");
    }

    /// <summary>İki istek de aynı anda "son hatırlatma yok" görmüş olsa bile yalnız biri gönderir.</summary>
    [Fact]
    public async Task AyniAndaIkiIstek_BiriGonderir_OtekiReddedilir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var durak = new Durak();
        await using var yavas = SabitSaatli(fikstur, s => s.ConfigureDbContext<Infrastructure.Tenancy.TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, "INTO [CompanyReminders]"))));
        var ozet = (await musavir.BakAsync(firma)).Email.Fingerprint;

        var bekleyen = Task.Run(() => (musavir with { Uygulama = yavas }).HatirlatDeneAsync(firma, ozet));
        await durak.VarildiAsync();
        var gecen = await musavir.HatirlatDeneAsync(firma, ozet);
        durak.Birak();

        gecen.StatusCode.Should().Be(HttpStatusCode.OK);
        await CakisirAsync(bekleyen);
        musavir.Iletiler(yetkili).Should().ContainSingle();
    }

    [Fact]
    public async Task BeklenenlerDegistiyse_Gonderilmez()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var ozet = (await musavir.BakAsync(firma)).Email.Fingerprint;

        await musavir.PersonelAsync(firma, "Sonradan");
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, ozet));

        ozet = (await musavir.BakAsync(firma)).Email.Fingerprint;
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, ozet, yol: ReminderChannel.WhatsApp));
        await musavir.NumaraYazAsync(firma);
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, ozet, yol: ReminderChannel.WhatsApp));
        musavir.Iletiler(yetkili).Should().BeEmpty();
    }

    /// <summary>
    /// Gitmeyen e-posta "gönderildi" sayılmaz. Günlük en ayrıntılı düzeyde bile ne metni ne adresi taşır.
    /// </summary>
    [Fact]
    public async Task EpostaGitmezse_SonucSoyler_GunlukMetniTasimaz()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma, "Uydurmaad");
        await musavir.NumaraYazAsync(firma);
        var gunluk = new Gunluk();
        await using var bozuk = Epostali(fikstur, ileti => throw new SmtpCommandException(
            SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, ileti.To + ileti.Body), s => s.AddSingleton<ILogEventSink>(gunluk));

        var sonuc = await (musavir with { Uygulama = bozuk }).HatirlatAsync(firma);

        sonuc.Reminder.Should().BeEquivalentTo(new { Recipients = 1, EmailsSent = 0, EmailsFailed = 1, HasWhatsApp = false });
        (await (musavir with { Uygulama = bozuk }).HatirlatAsync(firma, ReminderChannel.WhatsApp)).WhatsAppLink.Should().NotBeNull();
        musavir.Iletiler(yetkili).Should().BeEmpty();
        var yazilanlar = gunluk.Olaylar.Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception).ToList();
        yazilanlar.Should().ContainSingle(y => y.StartsWith("Hatırlatma gönderilemedi"));
        yazilanlar.Where(y => new[] { "Uydurmaad", "Kimlik fotokopisi", "wa.me", "0532", yetkili }.Any(y.Contains)).Should().BeEmpty();
    }

    /// <summary>Sunucu yanıt vermeden süre dolduysa ya da bağlantı koptuysa ileti gitmiş de olabilir; ne gönderildi ne gönderilemedi denir.</summary>
    [Fact]
    public async Task YaridaKalanEposta_BilinmiyorKalir_OtekiYetkiliyeGider()
    {
        var (musavir, firma, bir) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        var iki = await fikstur.Kimlik.KisiAsync();
        var uc = await fikstur.Kimlik.KisiAsync();
        (await fikstur.ErisimAcAsync(firma.Id, iki, "CompanyAdmin")).EnsureSuccessStatusCode();
        (await fikstur.ErisimAcAsync(firma.Id, uc, "CompanyAdmin")).EnsureSuccessStatusCode();
        await using var yavas = Epostali(fikstur, ileti =>
            ileti.To == bir ? throw new TaskCanceledException() : ileti.To == uc ? throw new IOException() : Task.CompletedTask);

        var sonuc = await (musavir with { Uygulama = yavas }).HatirlatAsync(firma);

        sonuc.Reminder.Should().BeEquivalentTo(new { Recipients = 3, EmailsSent = 1, EmailsFailed = 0 });
        musavir.Iletiler(iki).Should().ContainSingle();
    }

    /// <summary>Davetini kabul etmemiş yetkilinin adresi doğrulanmamıştır; numara da yoksa ulaşılacak yol yoktur.</summary>
    [Fact]
    public async Task GirisiniYapmamisYetkiliye_EpostaGitmez_NumaraVarsaWhatsAppKalir()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var davetli = KimlikFiksturu.YeniEposta();
        var firma = await musavir.FirmaAsync(yetkili: davetli);
        await musavir.PersonelAsync(firma);

        var yolsuz = await musavir.BakAsync(firma);
        yolsuz.Email.Should().BeEquivalentTo(new { HasInvitedAdmin = true, Fingerprint = (string?)null });
        yolsuz.Email.Recipients.Should().BeEmpty();
        yolsuz.WhatsApp.Should().Be(new ReminderWhatsAppDto(null, 0, null, null, null));
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, "x"));

        await musavir.NumaraYazAsync(firma);
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, "x"));
        var sonuc = await musavir.HatirlatAsync(firma, ReminderChannel.WhatsApp);

        sonuc.Reminder.Should().BeEquivalentTo(new { Recipients = 0, EmailsSent = 0, EmailsFailed = 0, HasWhatsApp = true });
        sonuc.WhatsAppLink.Should().NotBeNull();
        musavir.Iletiler(davetli).Should().BeEmpty();
    }

    [Fact]
    public async Task BekleyenYoksa_IkiYoldanDaHatirlatilamaz()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.NumaraYazAsync(firma);

        var bakilan = await musavir.BakAsync(firma);

        (bakilan.ConcernsCompany, bakilan.Email.Fingerprint, bakilan.WhatsApp.Fingerprint).Should().Be((false, null, null));
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, "x"));
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, "x", yol: ReminderChannel.WhatsApp));
        musavir.Iletiler(yetkili).Should().BeEmpty();
    }

    /// <summary>Tanınmayan yol e-posta sayılmaz.</summary>
    [Fact]
    public async Task TaninmayanYol_Reddedilir()
    {
        var (musavir, firma, _) = await HazirAsync();

        (await musavir.HatirlatDeneAsync(firma, "x", yol: (ReminderChannel)7)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Erişim gönderim anında yeniden sorulur: ekran açıkken kapatılan müşavir gönderemez, kapatılan yetkili almaz.</summary>
    [Fact]
    public async Task ErisimKapatilinca_MusavirGonderemez_YetkiliAlmaz()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        await musavir.PersonelAsync(firma);
        await musavir.NumaraYazAsync(firma);
        var ozet = (await musavir.BakAsync(firma)).Email.Fingerprint;

        await fikstur.KapatAsync(firma.Id, yetkili);
        await CakisirAsync(musavir.HatirlatDeneAsync(firma, ozet));
        ozet = (await musavir.BakAsync(firma)).Email.Fingerprint;
        await fikstur.KapatAsync(firma.Id, musavir.Eposta);

        (await musavir.HatirlatDeneAsync(firma, ozet)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await musavir.PanelAsync()).Should().BeEmpty();
        musavir.Iletiler(yetkili).Should().BeEmpty();
    }

    /// <summary>Hatırlatma yalnız firmanın müşavirinindir: yetkili 403, başka firmanın müşaviri 404 alır.</summary>
    [Fact]
    public async Task YetkiliVeYabanciMusavir_HatirlatmaUclarinaGiremez()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var yetkili = await KisiAsync(fikstur, _uygulama);
        var yabanci = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync(yetkili: yetkili.Eposta);
        await yabanci.FirmaAsync("Başka Ltd.");

        foreach (var (kisi, durum) in new[] { (yetkili, HttpStatusCode.Forbidden), (yabanci, HttpStatusCode.NotFound) })
        {
            (await kisi.BakDeneAsync(firma)).StatusCode.Should().Be(durum);
            (await kisi.HatirlatDeneAsync(firma, "x")).StatusCode.Should().Be(durum);
            (await kisi.NumaraYazDeneAsync(firma)).StatusCode.Should().Be(durum);
        }

        (await yetkili.PanelAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Numara_YazilirDuzeltilirSilinir_EskiEkranYeniNumarayiEzmez()
    {
        var (musavir, firma, _) = await HazirAsync();
        (await musavir.NumaraYazDeneAsync(firma, "0532 000")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await musavir.NumaraYazAsync(firma);
        var ilk = await musavir.BakAsync(firma);

        await CakisirAsync(musavir.NumaraYazDeneAsync(firma, "0532 000 00 02"));
        (await musavir.NumaraYazDeneAsync(firma, "0532 000 00 02", ilk.WhatsApp.Version)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await CakisirAsync(musavir.NumaraYazDeneAsync(firma, "0532 000 00 03", ilk.WhatsApp.Version));

        var ikinci = await musavir.BakAsync(firma);
        ikinci.WhatsApp.Number.Should().Be("905320000002");
        (await musavir.NumaraYazDeneAsync(firma, " ", ikinci.WhatsApp.Version)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await musavir.BakAsync(firma)).WhatsApp.Should().Be(new ReminderWhatsAppDto(null, 0, null, null, null));
    }

    /// <summary>Gerçekten uzun listede bağlantı sınırda kalır, taşanı sayar; e-posta herkesi yazar.</summary>
    [Fact]
    public async Task UzunListe_WhatsAppKisalir_EpostaTamdir()
    {
        var (musavir, firma, yetkili) = await HazirAsync();
        foreach (var no in Enumerable.Range(1, 60))
        {
            await musavir.PersonelAsync(firma, $"Şükrü Uydurma{no}");
        }

        await musavir.NumaraYazAsync(firma);
        var bakilan = await musavir.BakAsync(firma);
        await musavir.HatirlatAsync(firma);
        var sonuc = await musavir.HatirlatAsync(firma, ReminderChannel.WhatsApp);

        sonuc.WhatsAppLink!.Length.Should().BeLessThanOrEqualTo(ReminderText.MaximumLinkLength);
        bakilan.WhatsApp.Omitted.Should().BeInRange(60, 300);
        Ac(sonuc.WhatsAppLink).Should().Be(bakilan.WhatsApp.Text, "ekranda görülen kısa metin gider")
            .And.Contain($"ve {bakilan.WhatsApp.Omitted} belge daha. Tam liste Ekipzen'de");
        var metin = musavir.Iletiler(yetkili).Should().ContainSingle().Which.Body;
        Enumerable.Range(1, 60).Should().OnlyContain(no => metin.Contains($"Şükrü Uydurma{no} Kişi"));
    }

    /// <summary>Ekran bu biçime göre yazılmıştır.</summary>
    [Fact]
    public async Task Yanitlar_SozlesilenBicimdedir()
    {
        var (musavir, firma, _) = await HazirAsync();
        await musavir.PersonelAsync(firma);

        var panel = await JsonAsync(await musavir.PanelDeneAsync());
        var bakilan = await JsonAsync(await musavir.BakDeneAsync(firma));
        var sonuc = await JsonAsync(await musavir.HatirlatDeneAsync(firma, bakilan.GetProperty("email").GetProperty("fingerprint").GetString()));

        Adlar(panel[0]).Should().Equal("id", "name", "status");
        Adlar(panel[0].GetProperty("status")).Should().Equal("months", "expired", "missing", "payrolls", "concernsCompany", "lastReminder");
        panel[0].GetProperty("status").GetProperty("months").GetRawText().Should().Be("""[{"month":"2026-11-01","isReopened":false}]""");
        Adlar(bakilan).Should().Equal("concernsCompany", "email", "whatsApp", "lastReminder");
        Adlar(bakilan.GetProperty("email")).Should().Equal("text", "recipients", "hasInvitedAdmin", "fingerprint");
        Adlar(bakilan.GetProperty("whatsApp")).Should().Equal("text", "omitted", "number", "version", "fingerprint");
        Adlar(sonuc).Should().Equal("reminder", "whatsAppLink");
        Adlar(sonuc.GetProperty("reminder")).Should().Equal(
            "remindedAtUtc", "remindedBy", "recipients", "emailsSent", "emailsFailed", "hasWhatsApp");
    }

    /// <summary>Müşavir, girişini yapmış tek yetkilisi olan bir firma ve o yetkilinin adresi.</summary>
    private async Task<(Hatirlatmalar Musavir, Tenant Firma, string Yetkili)> HazirAsync()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var yetkili = await fikstur.Kimlik.KisiAsync();
        return (musavir, await musavir.FirmaAsync(yetkili: yetkili), yetkili);
    }

    private static async Task CakisirAsync(Task<HttpResponseMessage> istek)
    {
        var yanit = await istek;
        yanit.StatusCode.Should().Be(HttpStatusCode.Conflict, await yanit.Content.ReadAsStringAsync());
        (await JsonAsync(yanit)).GetProperty("code").GetString().Should().Be("record_changed");
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage yanit) =>
        JsonDocument.Parse(await yanit.Content.ReadAsStringAsync()).RootElement;

    private static List<string> Adlar(JsonElement nesne) => [.. nesne.EnumerateObject().Select(alan => alan.Name)];
}
