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
            s.AddSingleton<TimeProvider>(new SabitSaat(new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.Zero)));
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
        return firma;
    }

    public Task<HttpResponseMessage> PanelDeneAsync() => GonderAsync(HttpMethod.Get, "/api/musavir-paneli");

    public async Task<List<PanelCompanyDto>> PanelAsync() => await OkuAsync<List<PanelCompanyDto>>(await PanelDeneAsync());

    public Task<HttpResponseMessage> BakDeneAsync(Tenant firma) => GonderAsync(HttpMethod.Get, Adres(firma));

    public async Task<ReminderPreviewDto> BakAsync(Tenant firma) => await OkuAsync<ReminderPreviewDto>(await BakDeneAsync(firma));

    public Task<HttpResponseMessage> HatirlatDeneAsync(Tenant firma, string? ozet, Guid? gonderim = null, CancellationToken iptal = default) =>
        GonderAsync(HttpMethod.Post, Adres(firma), new { requestId = gonderim ?? Guid.NewGuid(), fingerprint = ozet }, iptal);

    public async Task<ReminderResultDto> GonderAsync(Tenant firma, string? ozet, Guid gonderim) =>
        await OkuAsync<ReminderResultDto>(await HatirlatDeneAsync(firma, ozet, gonderim));

    /// <summary>Ön izlemeye bakar, gördüğünü gönderir.</summary>
    public async Task<ReminderResultDto> HatirlatAsync(Tenant firma) =>
        await OkuAsync<ReminderResultDto>(await HatirlatDeneAsync(firma, (await BakAsync(firma)).Fingerprint));

    public Task<HttpResponseMessage> NumaraYazDeneAsync(Tenant firma, string? numara = Numara, byte[]? surum = null) =>
        GonderAsync(HttpMethod.Put, $"{Adres(firma)}/whatsapp-numarasi", new { number = numara, version = surum });

    public async Task NumaraYazAsync(Tenant firma, string numara = Numara) =>
        (await NumaraYazDeneAsync(firma, numara)).StatusCode.Should().Be(HttpStatusCode.NoContent);

    public List<EmailMessage> Iletiler(string eposta) =>
        Fikstur.Kimlik.Epostalar(eposta).Where(ileti => ileti.Subject.EndsWith("Ekipzen'de bekleyen işler", StringComparison.Ordinal)).ToList();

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

    private sealed class SabitSaat(DateTimeOffset simdi) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => simdi;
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
