using System.Net;
using System.Net.Http.Headers;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kapanis;
using FluentAssertions;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.Bordro;

/// <summary>Bir kişinin, bir firmanın bordrosuna istekleri. Tutarlar ve kişiler uydurmadır.</summary>
internal sealed record Bordrolar(Kapanislar Kapanis)
{
    public const string Kasim = "2026-11";

    public const string Ekim = "2026-10";

    /// <summary>Kasımdan önceki ayların matrahı; Ekim'in bordrosu Ekipzen'de olmadığı için yazılır.</summary>
    public static readonly MonthlyPayValues Matrah = MatrahOf(Kasim);

    /// <summary>45.000 lira brüt ücretin ve asgari ücretin, yılbaşından verilen aya kadar birikmiş matrahı.</summary>
    public static MonthlyPayValues MatrahOf(string ay)
    {
        var onceki = Tarih($"{ay}-01").Month - 1;
        return new MonthlyPayValues { TaxBaseBefore = onceki * 38_250m, MinimumWageTaxBaseBefore = onceki * 28_075.50m };
    }

    public int Personel => Kapanis.Izin.Personel;

    /// <summary>Ayarı yazılmış firma ve bordrosu hesaplanabilen Ayşe; yetkilinin gözünden. Ay açıktır.</summary>
    /// <param name="fikstur">Firmanın açılacağı fikstür.</param>
    /// <param name="ay">Bordrosu Ekipzen'de çıkacak ilk ay; önceki ayların matrahı ona yazılır.</param>
    public static async Task<Bordrolar> HazirAsync(FirmaFiksturu fikstur, string ay = Kasim)
    {
        var ayse = new Bordrolar(await Kapanislar.HazirAsync(fikstur));
        await Hesaplar.TamamAsync(ayse.AyarYazAsync());
        await Hesaplar.TamamAsync(ayse.GirdiYazAsync(MatrahOf(ay), ay));
        return ayse;
    }

    /// <summary>Kasımı kapatılmış firma: yetkilinin ve müşavirin gözünden.</summary>
    public static async Task<(Bordrolar Yetkili, Bordrolar Musavir)> KapaliAsync(FirmaFiksturu fikstur)
    {
        var yetkili = await HazirAsync(fikstur);
        await yetkili.Kapanis.KapatAsync();
        return (yetkili, await yetkili.MusavirAsync());
    }

    public async Task<Bordrolar> MusavirAsync() => new(await Kapanis.MusavirAsync());

    /// <summary>Aynı firmada bordrosu hesaplanabilen yeni bir personel.</summary>
    public async Task<Bordrolar> PersonelAsync(string ad, string giris = "2025-01-06", MonthlyPayValues? girdi = null)
    {
        var kisi = new Bordrolar(await Kapanis.PersonelAsync(ad, giris));
        await Hesaplar.TamamAsync(kisi.GirdiYazAsync(girdi ?? Matrah));
        return kisi;
    }

    /// <summary>Personelin kendi girişi.</summary>
    public Task<CalisanKisi> CalisanAsync() =>
        new FirmaTarafi(Kapanis.Izin.Fikstur, Kapanis.Izin.Firma, string.Empty, Kapanis.Izin.Token).CalisanAsync(Personel);

    public Task<HttpResponseMessage> AyDeneAsync(string ay = Kasim) => GonderAsync(HttpMethod.Get, $"bordro/{ay}-01");

    public async Task<PayrollMonthDto> AyAsync(string ay = Kasim) => await OkuAsync<PayrollMonthDto>(await AyDeneAsync(ay));

    public Task<HttpResponseMessage> KisiDeneAsync(string ay = Kasim) => GonderAsync(HttpMethod.Get, KisiAdresi(ay));

    public async Task<PayrollPersonDetailDto> KisiAsync(string ay = Kasim) =>
        await OkuAsync<PayrollPersonDetailDto>(await KisiDeneAsync(ay));

    public Task<HttpResponseMessage> GirdiYazAsync(MonthlyPayValues girdi, string ay = Kasim, byte[]? surum = null) =>
        GonderAsync(HttpMethod.Put, $"{KisiAdresi(ay)}/girdiler", new { version = surum, values = girdi });

    public Task<HttpResponseMessage> DokumYazAsync(
        IEnumerable<ExternalAmount> tutarlar, string ay = Kasim, byte[]? surum = null) =>
        GonderAsync(HttpMethod.Put, $"{KisiAdresi(ay)}/dokum", new { version = surum, amounts = tutarlar });

    /// <summary>Müşavirin programında da aynı sonuç çıkmış gibi yazar.</summary>
    public async Task DokumTutsunAsync(string ay = Kasim, decimal netFarki = 0m)
    {
        var kisi = await KisiAsync(ay);
        await Hesaplar.TamamAsync(DokumYazAsync(
            kisi.Payslips.Single().Comparison.Select(k =>
                new ExternalAmount(k.Line, k.Calculated + (k.Line == StatementLine.NetPay ? netFarki : 0m))),
            ay, kisi.External.Version));
    }

    public Task<HttpResponseMessage> SablonAsync(string ay = Kasim) => GonderAsync(HttpMethod.Get, $"bordro/{ay}-01/dokum-sablonu");

    public async Task<HttpResponseMessage> DosyaYukleAsync(byte[] dosya, string ay = Kasim)
    {
        using var istemci = (Kapanis.Izin.Uygulama ?? Kapanis.Izin.Fikstur.Kimlik.Uygulama).CreateClient();
        using var istek = new HttpRequestMessage(HttpMethod.Post, $"{Kapanis.Puantaj.FirmaAdresi}/bordro/{ay}-01/dokum")
        {
            Content = new MultipartFormDataContent { { new ByteArrayContent(dosya), "file", "dokum.xlsx" } },
        };
        istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Kapanis.Izin.Token);
        return await istemci.SendAsync(istek);
    }

    public Task<HttpResponseMessage> OnaylaDeneAsync(string? ozet, bool acikKalemlerle = true, Guid? gonderim = null, string ay = Kasim) =>
        GonderAsync(HttpMethod.Post, $"bordro/{ay}-01/onayla", new
        {
            requestId = gonderim ?? Guid.NewGuid(), fingerprint = ozet ?? "x", acceptsOpenItems = acikKalemlerle,
        });

    /// <summary>Bordroya bakar, gördüğünü onaylar.</summary>
    /// <returns>Onayın numarası.</returns>
    public async Task<int> OnaylaAsync(string ay = Kasim)
    {
        await Hesaplar.TamamAsync(OnaylaDeneAsync((await AyAsync(ay)).Fingerprint, ay: ay));
        return (await AyAsync(ay)).History[0].Id;
    }

    public Task<HttpResponseMessage> GeriAlDeneAsync(int onay, string? gerekce = "Avans eklenecek", string ay = Kasim) =>
        GonderAsync(HttpMethod.Post, $"bordro/{ay}-01/onayi-geri-al", new { payrollId = onay, reason = gerekce });

    public Task<HttpResponseMessage> AyarYazAsync(
        string ay = "2026-01", MealPayment? yemek = MealPayment.Card, EmployerDiscount? indirim = EmployerDiscount.General,
        byte[]? surum = null) =>
        GonderAsync(HttpMethod.Put, $"bordro-ayarlari/{ay}-01", new { version = surum, mealPayment = yemek, employerDiscount = indirim });

    public Task<HttpResponseMessage> AyarSilAsync(PayrollSettingsDto ayar) =>
        GonderAsync(HttpMethod.Post, $"bordro-ayarlari/{ayar.EffectiveFrom:yyyy-MM-dd}/sil", new { version = ayar.Version });

    public async Task<List<PayrollSettingsDto>> AyarlarAsync() =>
        await OkuAsync<List<PayrollSettingsDto>>(await GonderAsync(HttpMethod.Get, "bordro-ayarlari"));

    public Task<HttpResponseMessage> IcraYazDeneAsync(string teblig = "2026-11-10", decimal borc = 20_000m) =>
        GonderAsync(HttpMethod.Post, $"personel/{Personel}/icra", new
        {
            requestId = Guid.NewGuid(),
            garnishment = new GarnishmentCard
            {
                Office = "Deneme İcra Dairesi", FileNumber = "2026/1", ServedOn = Tarih(teblig), DeductionType = DeductionType.Enforcement,
                DebtAmount = borc, Rate = "1/4", Status = GarnishmentStatus.Open,
            },
        });

    private string KisiAdresi(string ay) => $"bordro/{ay}-01/personel/{Personel}";

    private Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string yol, object? govde = null) =>
        Kapanis.Puantaj.GonderAsync(yontem, $"{Kapanis.Puantaj.FirmaAdresi}/{yol}", govde);
}

internal static class CalisanBordrosu
{
    public static Task<List<MyPayslipMonthDto>> BordrolarimAsync(this CalisanKisi calisan) =>
        calisan.OkuAsync<List<MyPayslipMonthDto>>("ben/bordrolar");

    public static Task<HttpResponseMessage> BordromDeneAsync(this CalisanKisi calisan, string ay = Bordrolar.Kasim) =>
        calisan.GetirAsync($"ben/bordrolar/{ay}-01");

    public static async Task GoremezAsync(this CalisanKisi calisan, string ay = Bordrolar.Kasim)
    {
        (await calisan.BordrolarimAsync()).Should().NotContain(b => b.Month == Tarih($"{ay}-01"));
        (await calisan.BordromDeneAsync(ay)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
