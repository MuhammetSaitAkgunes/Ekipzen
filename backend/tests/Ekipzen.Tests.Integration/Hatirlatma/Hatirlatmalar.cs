using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Email;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Hatirlatma;

/// <summary>Bir müşavirin paneline ve hatırlatmalarına istekleri. Kişiler, belgeler ve numaralar uydurmadır.</summary>
/// <param name="Uygulama">Saati <see cref="Bugun"/> gününe sabitlenmiş uygulama; testler ay dönünce de aynı sonucu verir.</param>
internal sealed record Hatirlatmalar(FirmaFiksturu Fikstur, WebApplicationFactory<Program> Uygulama, string Eposta, string Token)
{
    public const string Numara = "0532 000 00 01";

    public static readonly DateOnly Bugun = new(2026, 12, 29);

    public static WebApplicationFactory<Program> SabitSaatli(FirmaFiksturu fikstur, Action<IServiceCollection>? servisler = null) =>
        fikstur.Kimlik.YeniUygulama(servisler: s =>
        {
            s.AddSingleton<TimeProvider>(new SabitSaat());
            servisler?.Invoke(s);
        });

    /// <summary>E-postanın gönderilişine araya giren uygulama; araya giren hata vermezse ileti gerçek klasöre yazılır.</summary>
    public static WebApplicationFactory<Program> Epostali(
        FirmaFiksturu fikstur, Func<EmailMessage, Task> araya, Action<IServiceCollection>? servisler = null) => SabitSaatli(fikstur, s =>
    {
        s.AddSingleton<IEmailSender>(p => new DenetlenenEposta(ActivatorUtilities.CreateInstance<FileOutboxEmailSender>(p), araya));
        servisler?.Invoke(s);
    });

    public static async Task<Hatirlatmalar> KisiAsync(FirmaFiksturu fikstur, WebApplicationFactory<Program> uygulama)
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return new Hatirlatmalar(fikstur, uygulama, eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    /// <summary>Bu kişinin müşaviri olduğu yeni firma.</summary>
    /// <param name="ad">Firmanın adı.</param>
    /// <param name="yetkili">Girişini yapmış yetkilinin adresi; boşsa yetkili davetini kabul etmemiştir.</param>
    public async Task<Tenant> FirmaAsync(string ad = "Çınar Ltd.", string? yetkili = null)
    {
        var firma = await Fikstur.KuruluFirmaAsync(ad, yetkili);
        await Fikstur.MusavirYapAsync(firma.Id, Eposta);
        await ErisimGunuAsync(firma, "2026-12-01");
        return firma;
    }

    /// <summary>Firmanın açık erişimleri o gün verilmiş sayılır. Uygulamaların saati sabit, erişimi açan isteğinki değildir.</summary>
    public Task ErisimGunuAsync(Tenant firma, string gun) => TestSunucusu.CalistirAsync(
        Fikstur.Kimlik.Veritabani.Ad, $"UPDATE TenantAccesses SET GrantedAtUtc = '{gun}' WHERE TenantId = {firma.Id} AND RevokedAtUtc IS NULL");

    public Task<HttpResponseMessage> PanelDeneAsync() => GonderAsync(HttpMethod.Get, "/api/musavir-paneli");

    public async Task<List<PanelCompanyDto>> PanelAsync() => await OkuAsync<List<PanelCompanyDto>>(await PanelDeneAsync());

    public Task<HttpResponseMessage> BakDeneAsync(Tenant firma) => GonderAsync(HttpMethod.Get, Adres(firma));

    public async Task<ReminderPreviewDto> BakAsync(Tenant firma) => await OkuAsync<ReminderPreviewDto>(await BakDeneAsync(firma));

    public Task<HttpResponseMessage> HatirlatDeneAsync(
        Tenant firma, string? ozet, Guid? gonderim = null, ReminderChannel yol = ReminderChannel.Email, CancellationToken iptal = default) =>
        GonderAsync(
            HttpMethod.Post, Adres(firma), new { requestId = gonderim ?? Guid.NewGuid(), channel = $"{yol}", fingerprint = ozet }, iptal);

    public async Task<ReminderResultDto> GonderAsync(
        Tenant firma, string? ozet, Guid gonderim, ReminderChannel yol = ReminderChannel.Email) =>
        await OkuAsync<ReminderResultDto>(await HatirlatDeneAsync(firma, ozet, gonderim, yol));

    /// <summary>Ön izlemeye bakar, gördüğünü gönderir.</summary>
    public async Task<ReminderResultDto> HatirlatAsync(Tenant firma, ReminderChannel yol = ReminderChannel.Email)
    {
        var bakilan = await BakAsync(firma);
        var ozet = yol == ReminderChannel.Email ? bakilan.Email.Fingerprint : bakilan.WhatsApp.Fingerprint;
        return await OkuAsync<ReminderResultDto>(await HatirlatDeneAsync(firma, ozet, yol: yol));
    }

    /// <summary>Dışarıdaki tetikleyicinin günlük isteği.</summary>
    /// <param name="uygulama">İsteği alan uygulama.</param>
    /// <param name="gun">İstek o gün gelmiş sayılır.</param>
    public static async Task<HttpResponseMessage> TetikleDeneAsync(WebApplicationFactory<Program> uygulama, string gun)
    {
        using var istemci = uygulama.CreateClient();
        istemci.DefaultRequestHeaders.Add("X-Operator-Key", KimlikFiksturu.OperatorAnahtari);
        return await istemci.PostAsync($"/api/operator/hatirlatmalar?gun={gun}", content: null);
    }

    public Task<SendAutomaticRemindersResult> TetikleAsync(string gun) => TetikleAsync(Uygulama, gun);

    public static async Task<SendAutomaticRemindersResult> TetikleAsync(WebApplicationFactory<Program> uygulama, string gun) =>
        await OkuAsync<SendAutomaticRemindersResult>(await TetikleDeneAsync(uygulama, gun));

    public Task<HttpResponseMessage> AyarlarDeneAsync() => GonderAsync(HttpMethod.Get, "/api/hatirlatmalar");

    public async Task<ReminderSettingsDto> AyarlarAsync() => await OkuAsync<ReminderSettingsDto>(await AyarlarDeneAsync());

    /// <param name="tur">Hatırlatma türünün adı.</param>
    /// <param name="acik">Gitsin mi?</param>
    /// <param name="firma">Boşsa bütün firmaları.</param>
    public Task<HttpResponseMessage> SecDeneAsync(string tur, bool acik, Tenant? firma = null) => GonderAsync(
        HttpMethod.Put, firma is null ? "/api/hatirlatmalar/secim" : $"{Adres(firma)}/secim", new { category = tur, isOn = acik });

    public async Task SecAsync(ReminderCategories tur, bool acik, Tenant? firma = null) =>
        (await SecDeneAsync($"{tur}", acik, firma)).StatusCode.Should().Be(HttpStatusCode.NoContent);

    public Task<HttpResponseMessage> NumaraYazDeneAsync(Tenant firma, string? numara = Numara, byte[]? surum = null) =>
        GonderAsync(HttpMethod.Put, $"{Adres(firma)}/whatsapp-numarasi", new { number = numara, version = surum });

    public async Task NumaraYazAsync(Tenant firma, string numara = Numara) =>
        (await NumaraYazDeneAsync(firma, numara)).StatusCode.Should().Be(HttpStatusCode.NoContent);

    public List<EmailMessage> Iletiler(string eposta) =>
        Fikstur.Kimlik.Epostalar(eposta).Where(ileti => ileti.Subject.EndsWith("Ekipzen'de bekleyen işler", StringComparison.Ordinal)).ToList();

    /// <summary>Müşavire kendi işini hatırlatan iletiler.</summary>
    public List<EmailMessage> KendiIletileri() =>
        Fikstur.Kimlik.Epostalar(Eposta).Where(ileti => ileti.Subject == "Ekipzen: bekleyen işleriniz").ToList();

    /// <summary>Kartı ve isteğe bağlı bir belgesiyle personel.</summary>
    public async Task<int> PersonelAsync(Tenant firma, string ad = "Uydurma", string giris = "2025-01-06", string? cikis = null)
    {
        var personel = new Employee
        {
            CreationRequestId = Guid.NewGuid(),
            FirstName = ad,
            LastName = "Kişi",
            HireDate = DateOnly.Parse(giris, System.Globalization.CultureInfo.InvariantCulture),
            TerminationDate = cikis is null ? null : DateOnly.Parse(cikis, System.Globalization.CultureInfo.InvariantCulture),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = "deneme",
        };
        await EkleAsync(firma, personel);
        return personel.Id;
    }

    public Task BelgeAsync(Tenant firma, int personel, string tur, DateOnly? sonTarih = null) => EkleAsync(firma, new EmployeeDocument
    {
        EmployeeId = personel,
        UploadRequestId = Guid.NewGuid(),
        TypeCode = tur,
        ExpiresOn = sonTarih,
        FileNameProtected = "deneme",
        FileId = Guid.NewGuid(),
        SizeBytes = 1,
        CreatedAtUtc = DateTime.UtcNow,
        CreatedByUserId = "deneme",
    });

    /// <summary>Metni yazılı bağlantıyı WhatsApp'ın okuyacağı gibi açar.</summary>
    public static string Ac(string baglanti) => Uri.UnescapeDataString(baglanti.Split("?text=")[1]);

    private static string Adres(Tenant firma) => $"/api/firmalar/{firma.Id}/hatirlatma";

    private async Task EkleAsync(Tenant firma, object kayit)
    {
        await using var kapsam = await Fikstur.Kimlik.Uygulama.Services.GetRequiredService<TenantScopeFactory>()
            .OpenAsync(firma.Id, CancellationToken.None);
        var baglam = kapsam.ServiceProvider.GetRequiredService<TenantDbContext>();
        baglam.Add(kayit);
        await baglam.SaveChangesAsync();
    }

    private async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string adres, object? govde = null, CancellationToken iptal = default)
    {
        using var istemci = Uygulama.CreateClient();
        using var istek = new HttpRequestMessage(yontem, adres) { Content = govde is null ? null : JsonContent.Create(govde) };
        istek.Headers.Authorization = new("Bearer", Token);
        return await istemci.SendAsync(istek, iptal);
    }

    private static async Task<T> OkuAsync<T>(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<T>(FirmaFiksturu.Json))!;
    }

    /// <summary>Kendiliğinden ilerlemeyen saat.</summary>
    public sealed class SabitSaat : TimeProvider
    {
        public DateTimeOffset Simdi { get; set; } = new(2026, 12, 29, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Simdi;
    }

    private sealed class DenetlenenEposta(IEmailSender asil, Func<EmailMessage, Task> araya) : IEmailSender
    {
        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            await araya(message);
            await asil.SendAsync(message, cancellationToken);
        }
    }
}
