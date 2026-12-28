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

    /// <param name="ay">Ayın başı için <c>2026-11</c>, ay içindeki işe dönüş için günüyle.</param>
    public Task<HttpResponseMessage> KuralYazAsync(bool firma, string ay, byte[]? surum, params (PayItem Kalem, decimal Deger)[] kalemler) =>
        Puantaj.GonderAsync(HttpMethod.Put, $"{KuralAdresi(firma)}/{Gun(ay)}", new
        {
            version = surum, values = kalemler.Select(k => new PayRuleValue(k.Kalem, k.Deger)),
        });

    public Task<HttpResponseMessage> KuralSilAsync(bool firma, PayRuleDto kural) => Puantaj.GonderAsync(
        HttpMethod.Post, $"{KuralAdresi(firma)}/{kural.EffectiveFrom:yyyy-MM-dd}/sil", new { version = kural.Version });

    public Task<HttpResponseMessage> KurallarDeneAsync(bool firma) => Puantaj.GonderAsync(HttpMethod.Get, KuralAdresi(firma));

    public async Task<PayRulesDto> KurallarAsync(bool firma) => await Izinler.OkuAsync<PayRulesDto>(await KurallarDeneAsync(firma));

    public Task<HttpResponseMessage> UcretYazAsync(string ay, decimal tutar, WageBasis tur = WageBasis.Gross, byte[]? surum = null) =>
        Puantaj.GonderAsync(HttpMethod.Put, $"{UcretAdresi}/{Gun(ay)}", new { version = surum, amount = tutar, basis = tur });

    public Task<HttpResponseMessage> UcretSilAsync(WageDto ucret) => Puantaj.GonderAsync(
        HttpMethod.Post, $"{UcretAdresi}/{ucret.EffectiveFrom:yyyy-MM-dd}/sil", new { version = ucret.Version });

    public Task<HttpResponseMessage> UcretlerDeneAsync() => Puantaj.GonderAsync(HttpMethod.Get, UcretAdresi);

    public async Task<IReadOnlyList<WageDto>> UcretlerAsync() => (await Izinler.OkuAsync<WagesDto>(await UcretlerDeneAsync())).Wages;

    public Task<HttpResponseMessage> HesapDeneAsync(int yil, int ay) =>
        Puantaj.GonderAsync(HttpMethod.Get, $"{Puantaj.PersonelAdresi}/puantaj/hesap?year={yil}&month={ay}");

    /// <summary>Ayda tek dönemi olan kişinin hesabı.</summary>
    public async Task<PeriodPayDto> HesapAsync(int yil, int ay) => (await DonemlerAsync(yil, ay)).Single();

    public async Task<IReadOnlyList<PeriodPayDto>> DonemlerAsync(int yil, int ay) =>
        (await Izinler.OkuAsync<EmployeePayDto>(await HesapDeneAsync(yil, ay))).Periods;

    public async Task<List<PayItemDto>> KalemlerAsync() => await Izinler.OkuAsync<List<PayItemDto>>(
        await Puantaj.GonderAsync(HttpMethod.Get, $"{Puantaj.FirmaAdresi}/hesap-kalemleri"));

    public static async Task TamamAsync(Task<HttpResponseMessage> istek)
    {
        var yanit = await istek;
        yanit.StatusCode.Should().Be(HttpStatusCode.NoContent, await yanit.Content.ReadAsStringAsync());
    }

    private static string Gun(string ay) => ay.Length == 7 ? $"{ay}-01" : ay;

    private string UcretAdresi => $"{Puantaj.PersonelAdresi}/ucretler";

    private string KuralAdresi(bool firma) => $"{(firma ? Puantaj.FirmaAdresi : Puantaj.PersonelAdresi)}/hesap-kurallari";
}
