using System.Net;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Puantaj;
using FluentAssertions;

namespace Ekipzen.Tests.Integration.EkKazanc;

/// <summary>Bir kişinin, hesap kurallarına, ücrete ve ek kazanç hesabına istekleri. Tutarlar uydurmadır.</summary>
internal sealed record Hesaplar(Puantajlar Puantaj)
{
    public async Task<Hesaplar> PersonelEkleAsync(string giris = "2025-01-06", string ad = "Burak") =>
        new(await Puantaj.PersonelEkleAsync(giris, ad));

    public Task<HttpResponseMessage> KuralYazAsync(bool firma, string ay, byte[]? surum, params (PayItem Kalem, decimal Deger)[] kalemler) =>
        Puantaj.GonderAsync(HttpMethod.Put, $"{KuralAdresi(firma)}/{ay}-01", new
        {
            version = surum, values = kalemler.Select(k => new PayRuleValue(k.Kalem, k.Deger)),
        });

    public Task<HttpResponseMessage> KuralSilAsync(bool firma, PayRuleDto kural) => Puantaj.GonderAsync(
        HttpMethod.Post, $"{KuralAdresi(firma)}/{kural.EffectiveFrom:yyyy-MM-dd}/sil", new { version = kural.Version });

    public Task<HttpResponseMessage> KurallarDeneAsync(bool firma) => Puantaj.GonderAsync(HttpMethod.Get, KuralAdresi(firma));

    public async Task<PayRulesDto> KurallarAsync(bool firma) => await Izinler.OkuAsync<PayRulesDto>(await KurallarDeneAsync(firma));

    public Task<HttpResponseMessage> UcretYazAsync(string ay, decimal tutar, WageBasis tur = WageBasis.Gross, byte[]? surum = null) =>
        Puantaj.GonderAsync(HttpMethod.Put, $"{UcretAdresi}/{ay}-01", new { version = surum, amount = tutar, basis = tur });

    public Task<HttpResponseMessage> UcretSilAsync(WageDto ucret) => Puantaj.GonderAsync(
        HttpMethod.Post, $"{UcretAdresi}/{ucret.EffectiveFrom:yyyy-MM-dd}/sil", new { version = ucret.Version });

    public Task<HttpResponseMessage> UcretlerDeneAsync() => Puantaj.GonderAsync(HttpMethod.Get, UcretAdresi);

    public async Task<List<WageDto>> UcretlerAsync() => await Izinler.OkuAsync<List<WageDto>>(await UcretlerDeneAsync());

    public Task<HttpResponseMessage> HesapDeneAsync(int yil, int ay) =>
        Puantaj.GonderAsync(HttpMethod.Get, $"{Puantaj.PersonelAdresi}/puantaj/hesap?year={yil}&month={ay}");

    public async Task<EmployeePayDto> HesapAsync(int yil, int ay) =>
        await Izinler.OkuAsync<EmployeePayDto>(await HesapDeneAsync(yil, ay));

    public async Task<List<PayItemDto>> KalemlerAsync() => await Izinler.OkuAsync<List<PayItemDto>>(
        await Puantaj.GonderAsync(HttpMethod.Get, $"{Puantaj.FirmaAdresi}/hesap-kalemleri"));

    public static async Task TamamAsync(Task<HttpResponseMessage> istek)
    {
        var yanit = await istek;
        yanit.StatusCode.Should().Be(HttpStatusCode.NoContent, await yanit.Content.ReadAsStringAsync());
    }

    private string UcretAdresi => $"{Puantaj.PersonelAdresi}/ucretler";

    private string KuralAdresi(bool firma) => $"{(firma ? Puantaj.FirmaAdresi : Puantaj.PersonelAdresi)}/hesap-kurallari";
}
