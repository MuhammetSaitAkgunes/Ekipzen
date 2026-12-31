using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Platform;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ekipzen.Tests.Integration.Personel;

/// <summary>Dosya, kişinin eşlemesi ve önizlemede ekledikleri.</summary>
internal sealed record Secim(byte[] Dosya, string Sayfa, int BaslikSatiri, Dictionary<int, ImportField> Esleme)
{
    /// <summary>Formun öteki alanları, ör. <c>wageFrom</c>.</summary>
    public Dictionary<string, string> Ekler { get; init; } = [];
}

/// <summary>Bir kişinin bir firmadaki aktarım istekleri.</summary>
internal sealed record AktarimMasasi(FirmaFiksturu Fikstur, Tenant Firma, string Token)
{
    public WebApplicationFactory<Program>? Uygulama { get; init; }

    private string Adres => $"/api/firmalar/{Firma.Id}/personel";

    public Task<HttpResponseMessage> SutunlarDeneAsync(byte[] dosya) => GonderAsync("aktarim/sutunlar", Form(dosya));

    public async Task<ImportColumnsDto> SutunlarAsync(byte[] dosya) => await OkuAsync<ImportColumnsDto>(await SutunlarDeneAsync(dosya));

    /// <summary>Kişi hiçbir şeyi değiştirmeden, tanınan sütunlarla.</summary>
    public async Task<Secim> TaninanAsync(byte[] dosya)
    {
        var sutunlar = await SutunlarAsync(dosya);
        return new Secim(dosya, sutunlar.Sheet, sutunlar.HeaderRow, sutunlar.Columns
            .Where(s => s.Field is not null).ToDictionary(s => s.Index, s => s.Field!.Value));
    }

    public Task<HttpResponseMessage> OnizleDeneAsync(Secim secim) => GonderAsync("aktarim/onizleme", Form(secim));

    public async Task<IReadOnlyList<ImportRowDto>> OnizleAsync(Secim secim) =>
        (await OkuAsync<EmployeeImportReport>(await OnizleDeneAsync(secim))).Rows;

    public Task<HttpResponseMessage> AktarDeneAsync(Secim secim, Guid gonderim)
    {
        var form = Form(secim);
        form.Add(new StringContent(gonderim.ToString()), "requestId");
        return GonderAsync("aktarim", form);
    }

    public async Task<IReadOnlyList<ImportRowDto>> AktarAsync(Secim secim, Guid? gonderim = null) =>
        (await OkuAsync<EmployeeImportReport>(await AktarDeneAsync(secim, gonderim ?? Guid.NewGuid()))).Rows;

    public async Task<EmployeeDto> EkleAsync(EmployeeCard kart) => await OkuAsync<EmployeeDto>(await GonderAsync(
        "", JsonContent.Create(new { requestId = Guid.NewGuid(), employee = kart }, options: FirmaFiksturu.Json)));

    public async Task<EmployeeDto> YenidenIseAlAsync(EmployeeDto acilan, EmployeeCard kart) =>
        await OkuAsync<EmployeeDto>(await GonderAsync($"{acilan.Id}/yeniden-ise-al", JsonContent.Create(
            new { requestId = Guid.NewGuid(), version = acilan.Version, employee = kart }, options: FirmaFiksturu.Json)));

    public async Task<EmployeeDto> OkuAsync(int id) => await OkuAsync<EmployeeDto>(await GonderAsync($"{id}", null));

    public async Task<PagedResult<EmployeeListItemDto>> AraAsync(string? aranan) => await OkuAsync<PagedResult<EmployeeListItemDto>>(
        await GonderAsync("ara", JsonContent.Create(new { search = aranan }, options: FirmaFiksturu.Json)));

    public async Task<IReadOnlyList<PayrollStatusDto>> DurumlarAsync(int id) =>
        (await OkuAsync<PayrollStatusesDto>(await GonderAsync($"{id}/sigorta-durumu", null))).Statuses;

    public async Task<IReadOnlyList<(DateOnly From, decimal? Amount, WageBasis Basis)>> UcretlerAsync(int id) =>
        [.. (await OkuAsync<WagesDto>(await GonderAsync($"{id}/ucretler", null))).Wages.Select(u => (u.EffectiveFrom, u.Amount, u.Basis))];

    public Task<int> SayAsync() => TestSunucusu.OkuAsync<int>(Firma.DatabaseName, "SELECT COUNT(*) FROM Employees");

    private static MultipartFormDataContent Form(byte[] dosya) => new() { { new ByteArrayContent(dosya), "file", "personel.xlsx" } };

    private static MultipartFormDataContent Form(Secim secim)
    {
        var form = Form(secim.Dosya);
        form.Add(new StringContent(secim.Sayfa), "sheet");
        form.Add(new StringContent($"{secim.BaslikSatiri}"), "headerRow");
        foreach (var (sutun, alan) in secim.Esleme)
        {
            form.Add(new StringContent($"{alan}"), $"columns[{sutun}]");
        }

        foreach (var (ad, deger) in secim.Ekler)
        {
            form.Add(new StringContent(deger), ad);
        }

        return form;
    }

    private static async Task<T> OkuAsync<T>(HttpResponseMessage yanit)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
        return (await yanit.Content.ReadFromJsonAsync<T>(FirmaFiksturu.Json))!;
    }

    private async Task<HttpResponseMessage> GonderAsync(string uc, HttpContent? govde)
    {
        using var istemci = (Uygulama ?? Fikstur.Kimlik.Uygulama).CreateClient();
        using var istek = new HttpRequestMessage(govde is null ? HttpMethod.Get : HttpMethod.Post, $"{Adres}/{uc}".TrimEnd('/'));
        istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        istek.Content = govde;
        return await istemci.SendAsync(istek);
    }
}
