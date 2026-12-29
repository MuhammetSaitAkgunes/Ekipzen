using System.Net;
using System.Text.Json;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using static Ekipzen.Tests.Integration.Hatirlatma.Hatirlatmalar;

namespace Ekipzen.Tests.Integration.Hatirlatma;

/// <summary>"Hatırlatmalar" ekranı: müşavirin seçimleri ve neyin ne zaman gittiği.</summary>
public sealed class HatirlatmaSecimiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>, IAsyncLifetime
{
    private WebApplicationFactory<Program> _uygulama = null!;

    public Task InitializeAsync()
    {
        _uygulama = SabitSaatli(fikstur);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _uygulama.DisposeAsync();

    /// <summary>Hepsi açık başlar. Seçim genelde ve firma firma ayrı durur, geneli açmak firmadaki istisnayı silmez.</summary>
    [Fact]
    public async Task Secimler_GenelVeFirmaFirmaDurur()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var a = await musavir.FirmaAsync("A Ltd.");
        var b = await musavir.FirmaAsync("B Ltd.");
        var ilk = await musavir.AyarlarAsync();
        ilk.Muted.Should().BeEmpty();
        ilk.Companies.Select(f => (f.Name, f.Available, f.Muted.Count, f.MutedByOthers.Count)).Should().Equal(("A Ltd.", true, 0, 0), ("B Ltd.", true, 0, 0));

        await musavir.SecAsync(ReminderCategories.MissingDocuments, acik: false);
        await musavir.SecAsync(ReminderCategories.MissingDocuments, acik: false, b);
        await musavir.SecAsync(ReminderCategories.PayrollApproval, acik: false, b);
        await musavir.SecAsync(ReminderCategories.PayrollApproval, acik: false, b);
        await musavir.SecAsync(ReminderCategories.MonthClosing, acik: true, a);

        var kapali = await musavir.AyarlarAsync();
        kapali.Muted.Should().Equal(ReminderCategories.MissingDocuments);
        kapali.Companies.Select(f => string.Join('+', f.Muted)).Should().Equal(string.Empty, "MissingDocuments+PayrollApproval");

        await musavir.SecAsync(ReminderCategories.MissingDocuments, acik: true);
        var acik = await musavir.AyarlarAsync();
        acik.Muted.Should().BeEmpty();
        acik.Companies[1].Muted.Should().HaveCount(2);
    }

    /// <summary>Öteki müşavirin kapattığı, firmaya giden türler adıyla görünür; onun kendi bordro hatırlatması kimseyi ilgilendirmez.</summary>
    [Fact]
    public async Task OtekiMusavirinKapattigi_Gorunur()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var oteki = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync();
        await fikstur.MusavirYapAsync(firma.Id, oteki.Eposta);
        await oteki.SecAsync(ReminderCategories.MonthClosing, acik: false);
        await oteki.SecAsync(ReminderCategories.MonthClosing, acik: false, firma);
        await oteki.SecAsync(ReminderCategories.PayrollApproval, acik: false);

        var gorulen = (await musavir.AyarlarAsync()).Companies.Single();

        gorulen.Muted.Should().BeEmpty();
        gorulen.MutedByOthers.Should().Equal(new MutedByOtherDto(ReminderCategories.MonthClosing, "Mehmet Kaya"));
        await fikstur.KapatAsync(firma.Id, oteki.Eposta);
        (await musavir.AyarlarAsync()).Companies.Single().MutedByOthers.Should().BeEmpty();
    }

    /// <summary>Öteki müşavirin genelde kapattığı bütün ortak firmalarda, tek firmada kapattığı yalnız orada görünür.</summary>
    [Fact]
    public async Task OtekiMusavirinTekFirmadaKapattigi_YalnizOradaGorunur()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var oteki = await KisiAsync(fikstur, _uygulama);
        var a = await musavir.FirmaAsync("A Ltd.");
        var b = await musavir.FirmaAsync("B Ltd.");
        await fikstur.MusavirYapAsync(a.Id, oteki.Eposta);
        await fikstur.MusavirYapAsync(b.Id, oteki.Eposta);

        await oteki.SecAsync(ReminderCategories.MonthClosing, acik: false);
        await oteki.SecAsync(ReminderCategories.MissingDocuments, acik: false, a);

        (await musavir.AyarlarAsync()).Companies.Select(f => string.Join('+', f.MutedByOthers.Select(m => m.Category)))
            .Should().Equal("MonthClosing+MissingDocuments", "MonthClosing");
    }

    /// <summary>
    /// Girişini yapmış yetkilisi olmayan firmaya hiçbir tür gitmez; ekran bunu bilir. Müşavirin kendisine giden, panelde firmaya
    /// yapılmış hatırlatma sayılmaz.
    /// </summary>
    [Fact]
    public async Task GirisiniYapmisYetkilisiOlmayanFirma_Soylenir()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync();
        await musavir.BelgeAsync(firma, await musavir.PersonelAsync(firma), "work_permit", new DateOnly(2027, 1, 10));
        await musavir.TetikleAsync("2026-12-29");

        var ayarlar = await musavir.AyarlarAsync();
        ayarlar.Companies.Single().HasRecipient.Should().BeFalse();
        ayarlar.History.Should().ContainSingle().Which.IsToCompany.Should().BeFalse();
        (await musavir.PanelAsync()).Single().Status!.LastReminder.Should().BeNull();

        var yetkili = await fikstur.Kimlik.KisiAsync();
        (await fikstur.ErisimAcAsync(firma.Id, yetkili, "CompanyAdmin")).EnsureSuccessStatusCode();
        (await musavir.AyarlarAsync()).Companies.Single().HasRecipient.Should().BeTrue();
        await fikstur.KapatAsync(firma.Id, yetkili);
        (await musavir.AyarlarAsync()).Companies.Single().HasRecipient.Should().BeFalse();
    }

    /// <summary>Çift basma ya da iki sekme: hepsi aynı anda gelse de hata olmaz, tek satır yazılır.</summary>
    [Fact]
    public async Task AyniAndaGelenSecimler_HataVermez_TekSatirYazilir()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync();
        foreach (var yer in new[] { null, firma })
        {
            var yanitlar = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => musavir.SecDeneAsync("MonthClosing", acik: false, yer)));
            yanitlar.Should().OnlyContain(y => y.StatusCode == HttpStatusCode.NoContent);
        }

        await using var platform = fikstur.Kimlik.Veritabani.YeniBaglam();
        var kisi = await platform.Users.Where(u => u.Email == musavir.Eposta).Select(u => u.Id).SingleAsync();
        (await platform.MutedReminders.Where(m => m.UserId == kisi).Select(m => m.TenantId).ToListAsync()).Should().BeEquivalentTo([(int?)null, firma.Id]);

        var karisik = await Task.WhenAll(Enumerable.Range(0, 12).Select(no => musavir.SecDeneAsync("MonthClosing", acik: no % 2 == 0)));
        karisik.Should().OnlyContain(y => y.StatusCode == HttpStatusCode.NoContent);
    }

    /// <summary>Elle ve kendiliğinden giden aynı geçmişte, yeniden eskiye. Öteki müşavire giden kendi iletisi görünmez.</summary>
    [Fact]
    public async Task Gecmis_NeyinNeZamanGittiginiGosterir()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var oteki = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync(yetkili: await fikstur.Kimlik.KisiAsync());
        await fikstur.MusavirYapAsync(firma.Id, oteki.Eposta);
        await musavir.BelgeAsync(firma, await musavir.PersonelAsync(firma), "work_permit", new DateOnly(2027, 1, 20));
        await musavir.NumaraYazAsync(firma);
        await musavir.TetikleAsync("2026-11-20");
        await musavir.TetikleAsync("2026-12-26");
        await musavir.HatirlatAsync(firma, ReminderChannel.WhatsApp);

        var gecmis = (await musavir.AyarlarAsync()).History;

        gecmis.Select(h => (h.IsToCompany, h.Reminder.RemindedBy, h.Reminder.HasWhatsApp, Turler: string.Join('+', h.Categories))).Should().BeEquivalentTo(
            new[]
            {
                (true, "Mehmet Kaya", true, string.Empty),
                (true, (string?)null, false, "MonthClosing+DocumentExpiry+MissingDocuments"),
                (false, null, false, "DocumentExpiry"),
            });
        gecmis.Where(h => h.Reminder.RemindedBy is null).Select(h => (h.Reminder.Recipients, h.Reminder.RemindedAtUtc)).Should().Equal(
            Enumerable.Repeat((1, new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc)), 2), "kayıt isteğin günündedir, öteki müşavir sayılmaz");
        gecmis[0].Reminder.HasWhatsApp.Should().BeTrue("en yenisi üstte");
        gecmis.Should().OnlyContain(h => h.CompanyId == firma.Id && h.CompanyName == "Çınar Ltd.");
    }

    /// <summary>Firma yetkilisi ve çalışan seçim yapamaz, geçmişi göremez; başka firmanın müşaviri o firmada seçemez.</summary>
    [Fact]
    public async Task YalnizFirmaninMusaviriSecer()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var yetkili = await KisiAsync(fikstur, _uygulama);
        var yabanci = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync(yetkili: yetkili.Eposta);
        await yabanci.FirmaAsync("Başka Ltd.");
        await musavir.PersonelAsync(firma);
        await musavir.TetikleAsync("2026-12-29");

        (await yetkili.SecDeneAsync("MonthClosing", acik: false)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await yetkili.SecDeneAsync("MonthClosing", acik: false, firma)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await yabanci.SecDeneAsync("MonthClosing", acik: false, firma)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yetkili.AyarlarAsync()).Should().BeEquivalentTo(new { Companies = Array.Empty<object>(), History = Array.Empty<object>() });
        (await yabanci.AyarlarAsync()).History.Should().BeEmpty();
        (await (musavir with { Token = "gecersiz" }).AyarlarDeneAsync()).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await musavir.AyarlarAsync()).Companies.Single().Muted.Should().BeEmpty();
    }

    [Theory]
    [InlineData("None")]
    [InlineData("MonthClosing, DocumentExpiry")]
    [InlineData("Bilinmeyen")]
    public async Task TekTurOlmayanSecim_Reddedilir(string tur)
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync();

        (await musavir.SecDeneAsync(tur, acik: false)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await musavir.SecDeneAsync(tur, acik: false, firma)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Okunamayan firma ekranı düşürmez; seçimi yine görünür, kendiliğinden giden geçmişi de.</summary>
    [Fact]
    public async Task OkunamayanFirma_EkraniDusurmez()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync(yetkili: await fikstur.Kimlik.KisiAsync());
        await musavir.PersonelAsync(firma);
        await musavir.TetikleAsync("2026-12-29");
        await musavir.SecAsync(ReminderCategories.MonthClosing, acik: false, firma);
        await fikstur.DurumYazAsync(firma.Id, TenantStatus.Frozen);

        var ayarlar = await musavir.AyarlarAsync();

        ayarlar.Companies.Single().Should().BeEquivalentTo(new { Available = false, Muted = new[] { ReminderCategories.MonthClosing } });
        ayarlar.History.Should().ContainSingle();
    }

    /// <summary>Ekran bu biçime göre yazılmıştır.</summary>
    [Fact]
    public async Task Yanit_SozlesilenBicimdedir()
    {
        var musavir = await KisiAsync(fikstur, _uygulama);
        var firma = await musavir.FirmaAsync(yetkili: await fikstur.Kimlik.KisiAsync());
        await musavir.PersonelAsync(firma);
        await musavir.TetikleAsync("2026-12-29");
        await musavir.SecAsync(ReminderCategories.PayrollApproval, acik: false);

        var yanit = JsonDocument.Parse(await (await musavir.AyarlarDeneAsync()).Content.ReadAsStringAsync()).RootElement;

        var beklenen = $$"""
            {"muted":["PayrollApproval"],
            "companies":[{"id":{{firma.Id}},"name":"Çınar Ltd.","available":true,"hasRecipient":true,"muted":[],"mutedByOthers":[]}],
            "historyDays":30,
            "history":[{"companyId":{{firma.Id}},"companyName":"Çınar Ltd.","categories":["MonthClosing","MissingDocuments"],"isToCompany":true,
            "reminder":{"remindedAtUtc":"2026-12-29T09:00:00Z","remindedBy":null,"recipients":1,"emailsSent":1,"emailsFailed":0,"hasWhatsApp":false} }]}
            """;
        JsonElement.DeepEquals(yanit, JsonDocument.Parse(beklenen).RootElement).Should().BeTrue(yanit.GetRawText());
    }
}
