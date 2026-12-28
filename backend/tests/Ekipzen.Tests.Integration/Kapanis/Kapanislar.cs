using System.Net;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Puantaj;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.Kapanis;

/// <summary>Bir kişinin, bir firmanın ay kapanışına istekleri. Personelinki <see cref="Hesap"/> içindedir; tutarlar uydurmadır.</summary>
internal sealed record Kapanislar(Hesaplar Hesap)
{
    public static readonly PayrollStatusValues Durum =
        new(InsuranceStatus.FullCoverage, "05510", DisabilityDegree.None, AppliesMinimumWageExemption: true);

    public Puantajlar Puantaj => Hesap.Puantaj;

    public Izinler Izin => Hesap.Puantaj.Izin;

    public string Veritabani => Izin.Firma.DatabaseName;

    /// <summary>Ücreti, sigorta durumu ve düzeni girilmiş Ayşe'nin firması; yetkilinin gözünden.</summary>
    public static async Task<Kapanislar> HazirAsync(FirmaFiksturu fikstur, string giris = "2025-01-06")
    {
        var (eposta, token) = await KisiAsync(fikstur);
        var izinler = new Izinler(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token, 0);
        (await izinler.DuzenYazAsync(DuzenGunu, Hafta())).EnsureSuccessStatusCode();
        return await new Kapanislar(new Hesaplar(new Puantajlar(izinler))).PersonelAsync(giris: giris);
    }

    public async Task<Kapanislar> MusavirAsync()
    {
        var (eposta, token) = await KisiAsync(Izin.Fikstur);
        await Izin.Fikstur.MusavirYapAsync(Izin.Firma.Id, eposta);
        return Ile(Izin with { Token = token });
    }

    public Kapanislar Uygulamada(WebApplicationFactory<Program> uygulama) => Ile(Izin with { Uygulama = uygulama });

    /// <summary>Aynı firmada ücreti ve sigorta durumu girilmiş yeni bir personel.</summary>
    public async Task<Kapanislar> PersonelAsync(string ad = "Ayşe", string giris = "2025-01-06")
    {
        var kisi = Ile(await Izin.PersonelEkleAsync(giris, ad));
        await Hesaplar.TamamAsync(kisi.Hesap.UcretYazAsync("2025-01", 45_000m));
        await Hesaplar.TamamAsync(kisi.DurumYazAsync("2025-01"));
        return kisi;
    }

    /// <summary>Kişiyi çıkarır ve yeniden işe alır; yeni dönemin ücretini ve durumunu yazmaz.</summary>
    public async Task CikipDonsunAsync(string cikis, string donus, string neden = "03")
    {
        await CikisYazAsync(cikis, neden);
        var kart = await Izin.KartAsync();
        var yanit = await Izin.YenidenIseAlAsync(
            kart, kart.Employee with { HireDate = Tarih(donus), TerminationDate = null, TerminationReason = null });
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
    }

    public async Task CikisYazAsync(string cikis, string? neden = "03")
    {
        var kart = await Izin.KartAsync();
        var yanit = await Izin.KartiDuzeltAsync(kart, kart.Employee with { TerminationDate = Tarih(cikis), TerminationReason = neden });
        yanit.StatusCode.Should().Be(HttpStatusCode.OK, await yanit.Content.ReadAsStringAsync());
    }

    /// <param name="ay">Ayın başı için <c>2026-11</c>, ay içindeki işe dönüş için günüyle.</param>
    public Task<HttpResponseMessage> DurumYazAsync(string ay, PayrollStatusValues? durum = null, byte[]? surum = null) =>
        Puantaj.GonderAsync(
            HttpMethod.Put, $"{Puantaj.PersonelAdresi}/sigorta-durumu/{(ay.Length == 7 ? $"{ay}-01" : ay)}",
            new { version = surum, values = durum ?? Durum });

    public async Task<PayrollStatusDto> DurumAsync(string ay) => (await OkuAsync<PayrollStatusesDto>(
        await Puantaj.GonderAsync(HttpMethod.Get, $"{Puantaj.PersonelAdresi}/sigorta-durumu")))
        .Statuses.Single(d => d.EffectiveFrom == Tarih($"{ay}-01"));

    public Task<HttpResponseMessage> DurumSilAsync(PayrollStatusDto durum) => Puantaj.GonderAsync(
        HttpMethod.Post, $"{Puantaj.PersonelAdresi}/sigorta-durumu/{durum.EffectiveFrom:yyyy-MM-dd}/sil", new { version = durum.Version });

    public async Task<List<MonthStateDto>> YilAsync(int yil = 2026) => await OkuAsync<List<MonthStateDto>>(
        await Puantaj.GonderAsync(HttpMethod.Get, $"{Adres}?year={yil}"));

    public Task<HttpResponseMessage> AyDeneAsync(string ay = "2026-11") => Puantaj.GonderAsync(HttpMethod.Get, $"{Adres}/{ay}-01");

    public async Task<MonthClosingDto> AyAsync(string ay = "2026-11") => await OkuAsync<MonthClosingDto>(await AyDeneAsync(ay));

    public Task<HttpResponseMessage> KapatDeneAsync(string ay = "2026-11", string? ozet = "x", Guid? gonderim = null) => Puantaj.GonderAsync(
        HttpMethod.Post, $"{Adres}/{ay}-01/kapat", new { requestId = gonderim ?? Guid.NewGuid(), fingerprint = ozet });

    /// <summary>Listeye bakar, gördüğünü onaylar.</summary>
    /// <returns>Kapanışın numarası.</returns>
    public async Task<int> KapatAsync(string ay = "2026-11")
    {
        var liste = await AyAsync(ay);
        liste.Items.Where(s => s.IsBlocker).Should().BeEmpty();
        await Hesaplar.TamamAsync(KapatDeneAsync(ay, liste.Fingerprint));
        return (await AyAsync(ay)).History[0].Id;
    }

    public Task<HttpResponseMessage> GeriAcDeneAsync(int kapanis, string? gerekce = "Eksik kalan mesai yazılacak", string ay = "2026-11") =>
        Puantaj.GonderAsync(HttpMethod.Post, $"{Adres}/{ay}-01/geri-ac", new { closingId = kapanis, reason = gerekce });

    public Task GeriAcAsync(int kapanis, string ay = "2026-11") => Hesaplar.TamamAsync(GeriAcDeneAsync(kapanis, ay: ay));

    public async Task<List<DateOnly>> DisindaKaldigiAylarAsync() => await OkuAsync<List<DateOnly>>(
        await Puantaj.GonderAsync(HttpMethod.Get, $"{Puantaj.PersonelAdresi}/disinda-kaldigi-aylar"));

    public static async Task ReddedilirAsync(Task<HttpResponseMessage> istek, HttpStatusCode durum, string? kod = null)
    {
        var yanit = await istek;
        yanit.StatusCode.Should().Be(durum, await yanit.Content.ReadAsStringAsync());
        (await SorunAsync(yanit)).Code.Should().Be(kod);
    }

    private string Adres => $"{Puantaj.FirmaAdresi}/ay-kapanislari";

    private Kapanislar Ile(Izinler izin) => new(new Hesaplar(new Puantajlar(izin)));

    private static async Task<(string Eposta, string Token)> KisiAsync(FirmaFiksturu fikstur)
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }
}
