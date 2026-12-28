using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using FluentAssertions;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.Puantaj;

/// <summary>Bir kişinin, bir personelin puantajına istekleri. Personel, düzen ve izin istekleri <see cref="Izinler"/> içindedir.</summary>
internal sealed record Puantajlar(Izinler Izin)
{
    private string FirmaAdresi => $"/api/firmalar/{Izin.Firma.Id}";

    private string PersonelAdresi => $"{FirmaAdresi}/personel/{Izin.Personel}";

    public static TimesheetEntryDetails Eksik(string ilk, string? son = null, string neden = "absent") => new()
    {
        Kind = TimesheetEntryKind.Absence, StartDate = Tarih(ilk), EndDate = Tarih(son ?? ilk), Reason = neden,
    };

    public static TimesheetEntryDetails Calisma(string gun, int dakika, TimesheetEntryKind tur = TimesheetEntryKind.Overtime) => new()
    {
        Kind = tur, StartDate = Tarih(gun), EndDate = Tarih(gun), Minutes = dakika,
    };

    public static TimesheetEntryDetails Yemek(string ilk, string son, int gun) => new()
    {
        Kind = TimesheetEntryKind.MealDays, StartDate = Tarih(ilk), EndDate = Tarih(son), MealDays = gun,
    };

    public async Task<Puantajlar> PersonelEkleAsync(string giris = "2025-01-06", string ad = "Ayşe") =>
        new(await Izin.PersonelEkleAsync(giris, ad));

    public Task<HttpResponseMessage> FirmaDeneAsync(string sorgu) => GonderAsync(HttpMethod.Get, $"{FirmaAdresi}/puantaj?{sorgu}");

    public async Task<CompanyTimesheetDto> FirmaAsync(int yil, int ay, string ek = "") =>
        await OkuAsync<CompanyTimesheetDto>(await FirmaDeneAsync($"year={yil}&month={ay}{ek}"));

    public Task<HttpResponseMessage> AyDeneAsync(int yil, int ay) =>
        GonderAsync(HttpMethod.Get, $"{PersonelAdresi}/puantaj?year={yil}&month={ay}");

    public async Task<EmployeeTimesheetDto> AyAsync(int yil, int ay) => await OkuAsync<EmployeeTimesheetDto>(await AyDeneAsync(yil, ay));

    public Task<HttpResponseMessage> YazDeneAsync(TimesheetEntryDetails kayit, Guid? gonderim = null, TimesheetEntryDto? yerine = null) =>
        GonderAsync(HttpMethod.Post, $"{PersonelAdresi}/puantaj-kayitlari", new
        {
            requestId = gonderim ?? Guid.NewGuid(), entry = kayit, replaced = yerine is null ? null : new { yerine.Id, yerine.Version },
        });

    public async Task<TimesheetEntryDto> YazAsync(TimesheetEntryDetails kayit, Guid? gonderim = null, TimesheetEntryDto? yerine = null) =>
        await OkuAsync<TimesheetEntryDto>(await YazDeneAsync(kayit, gonderim, yerine));

    public Task<HttpResponseMessage> GeriAlAsync(TimesheetEntryDto kayit) =>
        GonderAsync(HttpMethod.Post, $"{PersonelAdresi}/puantaj-kayitlari/{kayit.Id}/geri-al", new { version = kayit.Version });

    public Task<HttpResponseMessage> RaporDeneAsync(string ilk, string? son, Guid? gonderim = null) =>
        GonderAsync(HttpMethod.Post, $"{PersonelAdresi}/raporlar", new { requestId = gonderim ?? Guid.NewGuid(), startDate = ilk, endDate = son });

    public async Task<LeaveRequestDto> RaporAsync(string ilk, string son, Guid? gonderim = null) =>
        await OkuAsync<LeaveRequestDto>(await RaporDeneAsync(ilk, son, gonderim));

    public async Task<List<MissingReason>> NedenlerAsync() =>
        await OkuAsync<List<MissingReason>>(await GonderAsync(HttpMethod.Get, $"{FirmaAdresi}/eksik-gun-nedenleri"));

    private async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string adres, object? govde = null)
    {
        using var istemci = (Izin.Uygulama ?? Izin.Fikstur.Kimlik.Uygulama).CreateClient();
        using var istek = new HttpRequestMessage(yontem, adres);
        istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Izin.Token);
        istek.Content = govde is null ? null : JsonContent.Create(govde, options: FirmaFiksturu.Json);
        return await istemci.SendAsync(istek);
    }
}
