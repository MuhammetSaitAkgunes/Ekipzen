using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Ekipzen.Application.Features.Access;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ekipzen.Tests.Integration.Calisan;

/// <summary>Oturum açmış bir kişinin bir firmaya istekleri. Kişiler ve belgeler uydurmadır.</summary>
internal record Kisi(FirmaFiksturu Fikstur, Tenant Firma, string Eposta, string Token)
{
    public const string DosyaAdi = "Ayşe Yılmaz 11111111110 raporu.pdf";
    public static readonly byte[] Pdf = Encoding.UTF8.GetBytes("%PDF-1.7 uydurma-icerik");

    public WebApplicationFactory<Program>? Uygulama { get; init; }

    public string Adres => $"/api/firmalar/{Firma.Id}";

    public Task<HttpResponseMessage> GetirAsync(string yol) => GonderAsync(HttpMethod.Get, yol);

    public Task<HttpResponseMessage> PostaAsync(string yol, object? govde = null) =>
        GonderAsync(HttpMethod.Post, yol, govde is null ? null : JsonContent.Create(govde, options: FirmaFiksturu.Json));

    public async Task<T> OkuAsync<T>(string yol) => await OkuAsync<T>(await GetirAsync(yol));

    public static async Task<T> OkuAsync<T>(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<T>(FirmaFiksturu.Json))!;
    }

    public async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string yol, HttpContent? govde = null)
    {
        using var istemci = (Uygulama ?? Fikstur.Kimlik.Uygulama).CreateClient();
        using var istek = new HttpRequestMessage(yontem, yol.StartsWith('/') ? yol : $"{Adres}/{yol}") { Content = govde };
        istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        return await istemci.SendAsync(istek);
    }

    public Task<HttpResponseMessage> YukleAsync(
        string yol, DocumentDetails bilgi, byte[]? icerik = null, string ad = DosyaAdi, Guid? gonderim = null)
    {
        var dosya = new ByteArrayContent(icerik ?? Pdf);

        // Tarayıcı adı olduğu gibi yazar; .NET istemcisi ise kendisi kaçışlar.
        dosya.Headers.TryAddWithoutValidation(
            "Content-Disposition", $"form-data; name=\"file\"; filename*=UTF-8''{Uri.EscapeDataString(ad)}");
        return GonderAsync(HttpMethod.Post, yol, new MultipartFormDataContent
        {
            { new StringContent($"{gonderim ?? Guid.NewGuid()}"), "requestId" },
            { new StringContent(bilgi.Type!), "type" },
            { new StringContent($"{bilgi.ExpiresOn:yyyy-MM-dd}"), "expiresOn" },
            { new StringContent(bilgi.Description ?? string.Empty), "description" },
            dosya,
        });
    }

    public static async Task<Sorun> SorunAsync(HttpResponseMessage yanit) => (await yanit.Content.ReadFromJsonAsync<Sorun>())!;
}

/// <summary>Firmanın yetkilisi ya da müşaviri.</summary>
internal sealed record FirmaTarafi(FirmaFiksturu Fikstur, Tenant Firma, string Eposta, string Token)
    : Kisi(Fikstur, Firma, Eposta, Token)
{
    public static async Task<FirmaTarafi> YetkiliAsync(FirmaFiksturu fikstur, string firmaAdi = FirmaFiksturu.FirmaAdi)
    {
        var (eposta, token) = await KisiAsync(fikstur);
        return new FirmaTarafi(fikstur, await fikstur.KuruluFirmaAsync(firmaAdi, eposta), eposta, token);
    }

    public async Task<FirmaTarafi> MusavirAsync()
    {
        var (eposta, token) = await KisiAsync(Fikstur);
        await Fikstur.MusavirYapAsync(Firma.Id, eposta);
        return new FirmaTarafi(Fikstur, Firma, eposta, token);
    }

    public async Task<int> PersonelEkleAsync(string ad = "Ayşe", string giris = "2025-01-06")
    {
        var kart = new EmployeeCard { FirstName = ad, LastName = "Yılmaz", HireDate = DateOnly.Parse(giris) };
        return (await OkuAsync<EmployeeDto>(await PostaAsync("personel", new { requestId = Guid.NewGuid(), employee = kart }))).Id;
    }

    public Task<EmployeeDto> KartAsync(int personel) => OkuAsync<EmployeeDto>($"personel/{personel}");

    public async Task CikisYazAsync(int personel, DateOnly? gun, bool yanlisti = false)
    {
        var kart = await KartAsync(personel);
        var yanit = await GonderAsync(HttpMethod.Put, $"personel/{personel}", JsonContent.Create(
            new { version = kart.Version, employee = kart.Employee with { TerminationDate = gun }, datesWereWrong = yanlisti },
            options: FirmaFiksturu.Json));
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
    }

    public async Task YenidenIseAlAsync(int personel, DateOnly giris)
    {
        var kart = await KartAsync(personel);
        await OkuAsync<EmployeeDto>(await PostaAsync($"personel/{personel}/yeniden-ise-al", new
        {
            requestId = Guid.NewGuid(), version = kart.Version, employee = kart.Employee with { HireDate = giris, TerminationDate = null },
        }));
    }

    public Task<HttpResponseMessage> DavetAsync(int personel, string eposta) =>
        PostaAsync($"personel/{personel}/giris", new { email = eposta });

    public Task<HttpResponseMessage> GirisiKapatAsync(int personel) => PostaAsync($"personel/{personel}/giris/kapat");

    public Task<EmployeeLoginDto> GirisAsync(int personel) => OkuAsync<EmployeeLoginDto>($"personel/{personel}/giris");

    /// <summary>Kişiyi davet eder, kişi parolasını ve ikinci adımını kurup girer.</summary>
    public async Task<CalisanKisi> CalisanAsync(int? personel = null, string? eposta = null, string? token = null)
    {
        var numara = personel ?? await PersonelEkleAsync();
        var adres = eposta ?? KimlikFiksturu.YeniEposta();
        await OkuAsync<EmployeeLoginDto>(await DavetAsync(numara, adres));
        if (token is null)
        {
            (await Fikstur.Kimlik.GonderAsync("/api/auth/accept-invite", new
            {
                email = adres, token = Fikstur.Kimlik.DavetTokeni(adres), password = KimlikFiksturu.Parola,
            })).EnsureSuccessStatusCode();
            token = (await Fikstur.Kimlik.IkiAdimliGirisAsync(adres)).AccessToken;
        }

        return new CalisanKisi(Fikstur, Firma, numara, adres, token);
    }

    public Task<List<PendingSubmissionDto>> GelenlerAsync() => OkuAsync<List<PendingSubmissionDto>>("gelen-belgeler");

    public Task<HttpResponseMessage> KabulAsync(int personel, int gonderi, DocumentDetails bilgi) =>
        PostaAsync($"personel/{personel}/gelen-belgeler/{gonderi}/kabul", new { document = bilgi });

    public Task<HttpResponseMessage> ReddetAsync(int personel, int gonderi, string? neden) =>
        PostaAsync($"personel/{personel}/gelen-belgeler/{gonderi}/ret", new { message = neden });

    public Task<List<EmployeeDocumentDto>> ArsivAsync(int personel) =>
        OkuAsync<List<EmployeeDocumentDto>>($"personel/{personel}/belgeler");

    public async Task<EmployeeDocumentDto> ArsiveEkleAsync(int personel, string tur, string? aciklama = null) =>
        await OkuAsync<EmployeeDocumentDto>(await YukleAsync(
            $"personel/{personel}/belgeler", new DocumentDetails { Type = tur, Description = aciklama }));

    private static async Task<(string Eposta, string Token)> KisiAsync(FirmaFiksturu fikstur)
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }
}

/// <summary>Kendi girişinden giren çalışan.</summary>
internal sealed record CalisanKisi(FirmaFiksturu Fikstur, Tenant Firma, int Personel, string Eposta, string Token)
    : Kisi(Fikstur, Firma, Eposta, Token)
{
    public Task<HttpResponseMessage> KapiAsync() => GetirAsync("ben");

    public Task<MyLeavesDto> IzinlerAsync() => OkuAsync<MyLeavesDto>("ben/izinler");

    public Task<HttpResponseMessage> IzinIsteDeneAsync(
        string ilk, string son, string tur = "annual", string? not = null, Guid? gonderim = null) =>
        PostaAsync("ben/izinler", new
        {
            requestId = gonderim ?? Guid.NewGuid(), leave = new { type = tur, startDate = ilk, endDate = son, note = not },
        });

    public async Task<MyLeaveDto> IzinIsteAsync(string ilk, string son, string tur = "annual", string? not = null) =>
        await OkuAsync<MyLeaveDto>(await IzinIsteDeneAsync(ilk, son, tur, not));

    public Task<HttpResponseMessage> IzinGeriAlAsync(int izin, byte[] surum) =>
        PostaAsync($"ben/izinler/{izin}/geri-al", new { version = surum });

    public Task<MyDocumentsDto> BelgelerAsync() => OkuAsync<MyDocumentsDto>("ben/belgeler");

    public Task<HttpResponseMessage> GonderDeneAsync(
        string tur = "health_report", byte[]? icerik = null, string ad = DosyaAdi, Guid? gonderim = null, string? aciklama = null) =>
        YukleAsync("ben/belgeler", new DocumentDetails { Type = tur, Description = aciklama }, icerik, ad, gonderim);

    public async Task<MySubmissionDto> GonderAsync(string tur = "health_report") =>
        await OkuAsync<MySubmissionDto>(await GonderDeneAsync(tur));
}

internal sealed record Sorun(int Status, string Title, string? Code, Dictionary<string, string[]>? Errors);
