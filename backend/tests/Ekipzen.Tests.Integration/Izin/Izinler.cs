using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ekipzen.Tests.Integration.Izin;

/// <summary>Bir kişinin, bir firmadaki bir personelin izinlerine istekleri. Kişiler uydurmadır.</summary>
internal sealed record Izinler(FirmaFiksturu Fikstur, Tenant Firma, string Token, int Personel)
{
    public static readonly DateOnly DuzenGunu = new(2024, 1, 1);

    public WebApplicationFactory<Program>? Uygulama { get; init; }

    private string FirmaAdresi => $"/api/firmalar/{Firma.Id}";

    private string PersonelAdresi => $"{FirmaAdresi}/personel/{Personel}";

    /// <summary>Hafta içi günde dokuz saat; pazar hafta tatili, cumartesi verilen türde.</summary>
    public static WorkDay[] Hafta(DayKind cumartesi = DayKind.WeeklyRest) =>
    [
        .. Enumerable.Range(1, 5).Select(gun => new WorkDay((DayOfWeek)gun, DayKind.Work, 540)),
        new(DayOfWeek.Saturday, cumartesi, 0),
        new(DayOfWeek.Sunday, DayKind.WeeklyRest, 0),
    ];

    public static LeaveDetails IzinKarti(string ilk, string son, string tur = "annual") => new()
    {
        Type = tur, StartDate = Tarih(ilk), EndDate = Tarih(son),
    };

    public static DateOnly Tarih(string gun) => DateOnly.ParseExact(gun, "yyyy-MM-dd");

    /// <summary>Aynı firmada yeni bir personel.</summary>
    public async Task<Izinler> PersonelEkleAsync(string giris = "2025-01-06", string ad = "Ayşe")
    {
        var kart = new EmployeeCard { FirstName = ad, LastName = "Yılmaz", HireDate = Tarih(giris) };
        var yanit = await GonderAsync(
            HttpMethod.Post, $"{FirmaAdresi}/personel", new { requestId = Guid.NewGuid(), employee = kart });
        return this with { Personel = (await OkuAsync<EmployeeDto>(yanit)).Id };
    }

    public async Task<EmployeeDto> KartAsync() => await OkuAsync<EmployeeDto>(await GonderAsync(HttpMethod.Get, PersonelAdresi));

    public Task<HttpResponseMessage> KartiDuzeltAsync(EmployeeDto acilan, EmployeeCard kart, bool tarihYanlisti = false) =>
        GonderAsync(HttpMethod.Put, PersonelAdresi, new { version = acilan.Version, employee = kart, datesWereWrong = tarihYanlisti });

    public Task<HttpResponseMessage> YenidenIseAlAsync(EmployeeDto acilan, EmployeeCard kart) => GonderAsync(
        HttpMethod.Post, $"{PersonelAdresi}/yeniden-ise-al", new { requestId = Guid.NewGuid(), version = acilan.Version, employee = kart });

    public Task<HttpResponseMessage> DuzenYazAsync(DateOnly gun, WorkDay[] hafta, byte[]? surum = null) =>
        GonderAsync(HttpMethod.Put, $"{FirmaAdresi}/calisma-duzeni/{gun:yyyy-MM-dd}", new { version = surum, days = hafta });

    public Task<HttpResponseMessage> DuzenSilAsync(DateOnly gun) =>
        GonderAsync(HttpMethod.Delete, $"{FirmaAdresi}/calisma-duzeni/{gun:yyyy-MM-dd}");

    public async Task<List<WorkPatternDto>> DuzenlerAsync() =>
        await OkuAsync<List<WorkPatternDto>>(await GonderAsync(HttpMethod.Get, $"{FirmaAdresi}/calisma-duzeni"));

    public Task<HttpResponseMessage> KisiDuzeniYazAsync(DateOnly gun, WorkDay[] hafta) =>
        GonderAsync(HttpMethod.Put, $"{PersonelAdresi}/calisma-duzeni/{gun:yyyy-MM-dd}", new { days = hafta });

    public async Task<List<WorkPatternDto>> KisiDuzenleriAsync() =>
        await OkuAsync<List<WorkPatternDto>>(await GonderAsync(HttpMethod.Get, $"{PersonelAdresi}/calisma-duzeni"));

    public Task<HttpResponseMessage> GetirAsync() => GonderAsync(HttpMethod.Get, $"{PersonelAdresi}/izinler");

    public async Task<EmployeeLeaveDto> OkuAsync() => await OkuAsync<EmployeeLeaveDto>(await GetirAsync());

    /// <summary>Süren (ya da en son) dönemin hesabı.</summary>
    public async Task<LeaveAccountDto> HesapAsync() => (await OkuAsync()).Accounts[0];

    public async Task<PagedResult<CompanyLeaveDto>> FirmaninIzinleriAsync(string sorgu = "") =>
        await OkuAsync<PagedResult<CompanyLeaveDto>>(await GonderAsync(HttpMethod.Get, $"{FirmaAdresi}/izinler{sorgu}"));

    public async Task<PagedResult<LeaveBalanceDto>> BakiyelerAsync(string sorgu = "") =>
        await OkuAsync<PagedResult<LeaveBalanceDto>>(await GonderAsync(HttpMethod.Get, $"{FirmaAdresi}/izin-bakiyeleri{sorgu}"));

    public Task<HttpResponseMessage> GirDeneAsync(LeaveDetails izin, Guid? gonderim = null) =>
        GonderAsync(HttpMethod.Post, $"{PersonelAdresi}/izinler", new { requestId = gonderim ?? Guid.NewGuid(), leave = izin });

    public async Task<LeaveRequestDto> GirAsync(LeaveDetails izin) => await OkuAsync<LeaveRequestDto>(await GirDeneAsync(izin));

    public Task<HttpResponseMessage> OnaylaDeneAsync(LeaveRequestDto talep, bool avans = false) => GonderAsync(
        HttpMethod.Post, $"{PersonelAdresi}/izinler/{talep.Id}/onay", new { version = talep.Version, allowOverdraft = avans });

    public async Task<LeaveRequestDto> OnaylaAsync(LeaveRequestDto talep, bool avans = false) =>
        await OkuAsync<LeaveRequestDto>(await OnaylaDeneAsync(talep, avans));

    public Task<HttpResponseMessage> KapatDeneAsync(
        LeaveRequestDto talep, string islem, string? neden = null, string? calisana = null) => GonderAsync(
        HttpMethod.Post,
        $"{PersonelAdresi}/izinler/{talep.Id}/{islem}",
        new { version = talep.Version, reason = neden, messageToEmployee = calisana });

    public async Task<LeaveRequestDto> IptalAsync(LeaveRequestDto talep) =>
        await OkuAsync<LeaveRequestDto>(await KapatDeneAsync(talep, "iptal"));

    public Task<HttpResponseMessage> HareketDeneAsync(LeaveAdjustment hareket, Guid? gonderim = null) => GonderAsync(
        HttpMethod.Post, $"{PersonelAdresi}/izin-hareketleri", new { requestId = gonderim ?? Guid.NewGuid(), movement = hareket });

    public async Task<LeaveAccountDto> AcilisAsync(string gun, decimal kalan) => (await OkuAsync<EmployeeLeaveDto>(
        await HareketDeneAsync(new() { Kind = LeaveMovementKind.Opening, Date = Tarih(gun), Days = kalan }))).Accounts[0];

    public static async Task<T> OkuAsync<T>(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<T>(FirmaFiksturu.Json))!;
    }

    public static async Task<Sorun> SorunAsync(HttpResponseMessage yanit) => (await yanit.Content.ReadFromJsonAsync<Sorun>())!;

    private async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string adres, object? govde = null)
    {
        using var istemci = (Uygulama ?? Fikstur.Kimlik.Uygulama).CreateClient();
        using var istek = new HttpRequestMessage(yontem, adres);
        istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        istek.Content = govde is null ? null : JsonContent.Create(govde, options: FirmaFiksturu.Json);
        return await istemci.SendAsync(istek);
    }
}

internal sealed record Sorun(int Status, string Title, string? Code, int? RecordId, Dictionary<string, string[]>? Errors);
