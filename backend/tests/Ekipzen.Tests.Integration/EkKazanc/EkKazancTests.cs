using System.Net;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kimlik;
using Ekipzen.Tests.Integration.Puantaj;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using static Ekipzen.Tests.Integration.EkKazanc.Hesaplar;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Puantaj.Puantajlar;

namespace Ekipzen.Tests.Integration.EkKazanc;

/// <summary>Hesap kuralları, ücret ve puantajın ek kazancı; gerçek SQL Server ve gerçek erişim kapısıyla.</summary>
public sealed class EkKazancTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    /// <summary>
    /// Kabul ölçütü: puantaj doğru oranı, kaynağını ve tutarı gösterir. Kuralı ve ücreti iki rol de yazar, öteki rol aynısını görür.
    /// 45.000 lirada saat ücreti 200, günlük ücret 1.500 lira.
    /// </summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task FirmaVeKisiKurali_PuantajinHesabinaIsler(AccessRole rol)
    {
        var (yetkili, musavir) = await IkiRolAsync();
        var (yapan, bakan) = rol == AccessRole.CompanyAdmin ? (yetkili, musavir) : (musavir, yetkili);
        var burak = await yapan.PersonelEkleAsync();
        foreach (var kisi in new[] { yapan, burak })
        {
            await kisi.Puantaj.YazAsync(Calisma("2026-11-10", 120));
            await kisi.Puantaj.YazAsync(Calisma("2026-11-15", 300, TimesheetEntryKind.RestDayWork));
            await TamamAsync(kisi.UcretYazAsync("2026-01", 45_000m));
        }

        Satirlar(await bakan.HesapAsync(2026, 11)).Should().Equal(
            (PayItem.Overtime, 2m, 1.5m, PayRateSource.Law, 600m), (PayItem.RestDayWork, 1m, 1.5m, PayRateSource.Law, 2_250m));

        await TamamAsync(yapan.KuralYazAsync(firma: true, "2026-06", null, (PayItem.Overtime, 2m), (PayItem.DailyMeal, 200m)));
        await TamamAsync(yapan.KuralYazAsync(firma: false, "2026-06", null, (PayItem.RestDayWork, 2m), (PayItem.MonthlyHours, 200m)));

        var hesap = await bakan.HesapAsync(2026, 11);
        Satirlar(hesap).Should().Equal(
            (PayItem.Overtime, 2m, 2m, PayRateSource.Company, 900m),
            (PayItem.RestDayWork, 1m, 2m, PayRateSource.Employee, 3_000m),
            (PayItem.DailyMeal, 22m, 200m, PayRateSource.Company, 4_400m));
        hesap.Should().BeEquivalentTo(new
        {
            Wage = new WageTerms(45_000m, WageBasis.Gross), MonthlyHours = new AppliedRate(PayItem.MonthlyHours, 200m, PayRateSource.Employee),
            Total = 8_300m,
        });
        hesap.Notices.Should().BeEmpty();
        Satirlar(await burak.HesapAsync(2026, 11)).Should().Equal(
            [(PayItem.Overtime, 2m, 2m, PayRateSource.Company, 800m), (PayItem.RestDayWork, 1m, 1.5m, PayRateSource.Law, 2_250m),
            (PayItem.DailyMeal, 22m, 200m, PayRateSource.Company, 4_400m)], "kişinin kuralı başkasına işlemez");

        var kisinin = await bakan.KurallarAsync(firma: false);
        kisinin.Applied.Select(o => (o.Item, o.Value, o.Source)).Should().Equal(
            (PayItem.Overtime, 2m, PayRateSource.Company), (PayItem.ExtraHours, 1.25m, PayRateSource.Law),
            (PayItem.RestDayWork, 2m, PayRateSource.Employee), (PayItem.HolidayWork, 1m, PayRateSource.Law),
            (PayItem.MonthlyHours, 200m, PayRateSource.Employee), (PayItem.DailyMeal, 200m, PayRateSource.Company));
        kisinin.Rules.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            EffectiveFrom = Tarih("2026-06-01"), IsCurrent = true,
            Values = new[] { new PayRuleValue(PayItem.RestDayWork, 2m), new PayRuleValue(PayItem.MonthlyHours, 200m) },
        });
        (await bakan.KurallarAsync(firma: true)).Applied.Should().NotContain(o => o.Source == PayRateSource.Employee);
        (await bakan.KalemlerAsync()).Select(k => (k.Item, k.Limit, k.Law)).Should().Equal(
            (PayItem.Overtime, LegalLimit.AtLeast, 1.5m), (PayItem.ExtraHours, LegalLimit.AtLeast, 1.25m),
            (PayItem.RestDayWork, LegalLimit.AtLeast, 1.5m), (PayItem.HolidayWork, LegalLimit.AtLeast, 1m),
            (PayItem.MonthlyHours, LegalLimit.AtMost, 225m), (PayItem.DailyMeal, LegalLimit.None, null));
    }

    /// <summary>Kabul ölçütü: yeni kural ve zam geçmiş ayı değiştirmez; silinince bir öncekine dönülür.</summary>
    [Fact]
    public async Task YeniKuralVeZam_GecmisAyiDegistirmez()
    {
        var ayse = await HazirAsync();
        await ayse.Puantaj.YazAsync(Calisma("2026-10-13", 60));
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 60));
        await TamamAsync(ayse.UcretYazAsync("2026-01", 45_000m));
        await TamamAsync(ayse.KuralYazAsync(firma: true, "2026-01", null, (PayItem.Overtime, 1.75m)));
        var ekim = await ayse.HesapAsync(2026, 10);
        ekim.Total.Should().Be(350m);

        await TamamAsync(ayse.KuralYazAsync(firma: true, "2026-11", null, (PayItem.Overtime, 2m)));
        await TamamAsync(ayse.UcretYazAsync("2026-11", 90_000m, WageBasis.Net));

        (await ayse.HesapAsync(2026, 10)).Should().BeEquivalentTo(ekim);
        (await ayse.HesapAsync(2026, 11)).Should().BeEquivalentTo(new { Wage = new WageTerms(90_000m, WageBasis.Net), Total = 800m });

        await TamamAsync(ayse.UcretSilAsync((await ayse.UcretlerAsync())[0]));
        await TamamAsync(ayse.KuralSilAsync(firma: true, (await ayse.KurallarAsync(firma: true)).Rules[0]));
        (await ayse.HesapAsync(2026, 11)).Total.Should().Be(350m);
    }

    /// <summary>Kabul ölçütü: kanunun altındaki oran nedeniyle reddedilir, hiçbir şey yazılmaz.</summary>
    [Fact]
    public async Task KanununAltindakiOran_Reddedilir_YazilmamisKalir()
    {
        var ayse = await HazirAsync();

        foreach (var firma in new[] { true, false })
        {
            var yanit = await ayse.KuralYazAsync(firma, "2026-11", null, (PayItem.Overtime, 1.4m), (PayItem.HolidayWork, 2m));

            yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await SorunAsync(yanit)).Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new KeyValuePair<string, string[]>(
                "Overtime", ["Fazla çalışma en az 1,5 olabilir. Dayanak: 4857 sayılı İş Kanunu md. 41; İş Kanununa İlişkin Fazla Çalışma ve Fazla Sürelerle Çalışma Yönetmeliği md. 4."]));
            (await ayse.KurallarAsync(firma)).Rules.Should().BeEmpty();
        }

        (await ayse.UcretYazAsync("2026-11", 0m)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ayse.HesapDeneAsync(2032, 1)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ayse.HesapDeneAsync(2026, 13)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Kabul ölçütü: ücreti olmayanda tutar uydurulmaz, eksik olduğu söylenir.</summary>
    [Fact]
    public async Task UcretYoksa_OranGorunur_TutarBosGelir()
    {
        var ayse = await HazirAsync();
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 60));
        await TamamAsync(ayse.UcretYazAsync("2026-12", 45_000m));

        var hesap = await ayse.HesapAsync(2026, 11);

        Satirlar(hesap).Should().Equal((PayItem.Overtime, 1m, 1.5m, PayRateSource.Law, null));
        (hesap.Wage, hesap.Total).Should().Be((null, null));
        hesap.Notices.Should().Equal([PayNotice.WageMissing], "aralık ücreti kasımda geçerli değildir");
    }

    /// <summary>Kabul ölçütü: arife yarım gündür, tatil çalışmasının aşan saati söylenir.</summary>
    [Fact]
    public async Task ArifeVeUzunTatilCalismasi_PuantajdanHesabaGecer()
    {
        var ayse = await HazirAsync();
        await TamamAsync(ayse.UcretYazAsync("2026-01", 45_000m));
        await ayse.Puantaj.YazAsync(Calisma("2026-10-28", 240, TimesheetEntryKind.HolidayWork));
        await ayse.Puantaj.YazAsync(Calisma("2026-10-29", 660, TimesheetEntryKind.HolidayWork));

        var hesap = await ayse.HesapAsync(2026, 10);

        Satirlar(hesap).Should().Equal((PayItem.HolidayWork, 1.5m, 1m, PayRateSource.Law, 2_250m));
        hesap.Notices.Should().Equal(PayNotice.RestWorkBeyondDay);
    }

    /// <summary>Kabul ölçütü: öteki firma görmez ve değiştiremez. İki firmada da aynı numaralı personel vardır.</summary>
    [Fact]
    public async Task OtekiFirmadanVeBaskaPersonelden_GorunmezDegistirilemez()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var a = await MusavirinFirmasiAsync("A Ltd.", eposta, token);
        var b = await MusavirinFirmasiAsync("B Ltd.", eposta, token);
        a.Puantaj.Izin.Personel.Should().Be(b.Puantaj.Izin.Personel, "denemenin anlamı numaraların aynı olmasına bağlı");
        await TamamAsync(a.UcretYazAsync("2026-01", 45_000m));
        await TamamAsync(a.KuralYazAsync(firma: true, "2026-01", null, (PayItem.Overtime, 2m)));
        await TamamAsync(a.KuralYazAsync(firma: false, "2026-01", null, (PayItem.Overtime, 3m)));
        var (ucret, kural) = ((await a.UcretlerAsync()).Single(), (await a.KurallarAsync(firma: false)).Rules.Single());

        (await b.UcretlerAsync()).Should().BeEmpty();
        (await b.KurallarAsync(firma: true)).Rules.Should().BeEmpty();
        (await b.KurallarAsync(firma: false)).Applied.Should().OnlyContain(o => o.Source == PayRateSource.Law);
        var komsu = await a.PersonelEkleAsync();
        (await komsu.UcretlerAsync()).Should().BeEmpty();
        (await komsu.KurallarAsync(firma: false)).Rules.Should().BeEmpty();
        foreach (var baska in new[] { b, komsu })
        {
            // Kayıt orada olmadığı için silinecek bir şey yoktur; asıl kayıt yerinde kalır.
            await TamamAsync(baska.UcretSilAsync(ucret));
            await TamamAsync(baska.KuralSilAsync(firma: false, kural));
        }

        var olmayan = new Hesaplar(b.Puantaj with { Izin = b.Puantaj.Izin with { Personel = komsu.Puantaj.Izin.Personel } });
        var (_, yabanciToken) = await GirisYapmisKisiAsync();
        var yabanci = new Hesaplar(a.Puantaj with { Izin = a.Puantaj.Izin with { Token = yabanciToken } });
        foreach (var kimse in new[] { olmayan, yabanci })
        {
            HttpResponseMessage[] yanitlar =
            [
                await kimse.UcretlerDeneAsync(), await kimse.UcretYazAsync("2026-02", 1m), await kimse.UcretSilAsync(ucret),
                await kimse.KurallarDeneAsync(firma: false), await kimse.KuralYazAsync(firma: false, "2026-02", null, (PayItem.Overtime, 2m)),
                await kimse.KuralSilAsync(firma: false, kural), await kimse.HesapDeneAsync(2026, 11),
            ];
            yanitlar.Should().OnlyContain(y => y.StatusCode == HttpStatusCode.NotFound);
        }

        (await a.UcretlerAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(ucret);
        (await a.KurallarAsync(firma: false)).Rules.Should().ContainSingle().Which.Should().BeEquivalentTo(kural);
    }

    /// <summary>Başkasının değişikliği ezilmez ve sorulmadan silinmez; yanıtı ulaşmayan istek yinelenebilir.</summary>
    [Fact]
    public async Task DuzeltmeVeSilme_GorulenSurumeBaglidir()
    {
        var ayse = await HazirAsync();
        foreach (var firma in new[] { true, false })
        {
            await TamamAsync(ayse.KuralYazAsync(firma, "2026-11", null, (PayItem.Overtime, 2m), (PayItem.DailyMeal, 100m)));
            await TamamAsync(ayse.KuralYazAsync(firma, "2026-11", null, (PayItem.DailyMeal, 100m), (PayItem.Overtime, 2m)));
            await CakisirAsync(ayse.KuralYazAsync(firma, "2026-11", null, (PayItem.Overtime, 3m)));
            var ilk = (await ayse.KurallarAsync(firma)).Rules.Single();

            await TamamAsync(ayse.KuralYazAsync(firma, "2026-11", ilk.Version, (PayItem.Overtime, 3m)));
            var duzeltilen = (await ayse.KurallarAsync(firma)).Rules.Single();
            duzeltilen.Values.Should().Equal([new PayRuleValue(PayItem.Overtime, 3m)], "çıkarılan kalem de silinir");
            await CakisirAsync(ayse.KuralYazAsync(firma, "2026-11", ilk.Version, (PayItem.Overtime, 4m)));
            await CakisirAsync(ayse.KuralSilAsync(firma, ilk));

            await TamamAsync(ayse.KuralSilAsync(firma, duzeltilen));
            await TamamAsync(ayse.KuralSilAsync(firma, duzeltilen));
            await CakisirAsync(ayse.KuralYazAsync(firma, "2026-11", duzeltilen.Version, (PayItem.Overtime, 4m)));
        }

        await TamamAsync(ayse.UcretYazAsync("2026-11", 45_000m));
        await TamamAsync(ayse.UcretYazAsync("2026-11", 45_000m));
        await CakisirAsync(ayse.UcretYazAsync("2026-11", 45_000m, WageBasis.Net));
        var ucret = (await ayse.UcretlerAsync()).Single();
        await TamamAsync(ayse.UcretYazAsync("2026-11", 46_000m, WageBasis.Net, ucret.Version));
        await CakisirAsync(ayse.UcretYazAsync("2026-11", 47_000m, surum: ucret.Version));
        await CakisirAsync(ayse.UcretSilAsync(ucret));
        (await ayse.UcretlerAsync()).Single().Should().BeEquivalentTo(new { Amount = 46_000m, Basis = WageBasis.Net, IsCurrent = true });
    }

    /// <summary>Aynı anda gelen istekler ya yazılır ya nedeniyle reddedilir; hiçbiri beklenmeyen hatayla bitmez.</summary>
    [Fact]
    public async Task AyniAndaYazmaVeSilme_TekKayitBirakir_HataVermez()
    {
        var ayse = await HazirAsync();
        for (var tur = 1; tur <= 24; tur++)
        {
            var ay = $"{new DateOnly(2024, 12, 1).AddMonths(tur):yyyy-MM}";
            await YapilirYaDaCakisirAsync(Yinele(4, () => ayse.UcretYazAsync(ay, 45_000m)));
            await YapilirYaDaCakisirAsync(Yinele(4, () => ayse.KuralYazAsync(true, ay, null, (PayItem.Overtime, 2m))));
            var ucret = (await ayse.UcretlerAsync())[0];
            var kural = (await ayse.KurallarAsync(firma: true)).Rules[0];

            await YapilirYaDaCakisirAsync(
                [ayse.UcretYazAsync(ay, 50_000m, surum: ucret.Version), ayse.UcretSilAsync(ucret), ayse.UcretSilAsync(ucret)]);
            await YapilirYaDaCakisirAsync(
                [ayse.KuralYazAsync(true, ay, kural.Version, (PayItem.Overtime, 3m)), ayse.KuralSilAsync(true, kural), ayse.KuralSilAsync(true, kural)]);
        }

        (await ayse.UcretlerAsync()).Should().OnlyContain(u => u.Amount == 50_000m, "düzeltme kazandıysa kayıt durur, silme kazandıysa gider");
    }

    /// <summary>Yeniden işe alınanın eski ücreti yeni döneme taşınmaz; eski aylar eski ücretle kalır.</summary>
    [Fact]
    public async Task YenidenIseAlinanda_UcretYenidenIstenir()
    {
        var ayse = await HazirAsync();
        await TamamAsync(ayse.UcretYazAsync("2025-01", 30_000m));
        await TamamAsync(ayse.KuralYazAsync(firma: false, "2025-01", null, (PayItem.HolidayWork, 2m)));
        await ayse.Puantaj.YazAsync(Calisma("2026-06-09", 60));
        var kart = await ayse.Puantaj.Izin.KartAsync();
        (await ayse.Puantaj.Izin.KartiDuzeltAsync(kart, kart.Employee with { TerminationDate = Tarih("2026-06-30") })).EnsureSuccessStatusCode();
        kart = await ayse.Puantaj.Izin.KartAsync();
        (await ayse.Puantaj.Izin.YenidenIseAlAsync(kart, kart.Employee with { HireDate = Tarih("2026-11-02"), TerminationDate = null }))
            .EnsureSuccessStatusCode();
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 60));

        (await ayse.HesapAsync(2026, 6)).Total.Should().Be(200m);
        (await ayse.HesapAsync(2026, 11)).Notices.Should().Equal(PayNotice.WageMissing, PayNotice.EmployeeRuleLapsed);
        (await ayse.UcretlerAsync()).Single().IsCurrent.Should().BeFalse();
        (await ayse.KurallarAsync(firma: false)).ContractStart.Should().Be(Tarih("2026-11-01"), "yeni kural formu eski dönemden dolmamalı");
    }

    /// <summary>Tam süreliye geçenin kuralında kısmi süreli saat kalırsa tutar katlanır; hesap bunu söyler.</summary>
    [Fact]
    public async Task KismidenTamSureliyeGecende_KalanAylikSaat_Uyarilir()
    {
        var ayse = await HazirAsync();
        await TamamAsync(ayse.UcretYazAsync("2026-01", 45_000m));
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 120));
        WorkDay[] yarim = [.. Hafta().Select(g => g.Kind == DayKind.Work ? g with { Minutes = 240 } : g)];
        (await ayse.Puantaj.Izin.KisiDuzeniYazAsync(Tarih("2026-01-01"), yarim)).EnsureSuccessStatusCode();
        await CalismaSekliAsync(ayse, WorkType.PartTime);
        await TamamAsync(ayse.KuralYazAsync(firma: false, "2026-01", null, (PayItem.MonthlyHours, 100m)));
        (await ayse.HesapAsync(2026, 11)).Should().BeEquivalentTo(new { Total = 1_350m, Notices = Array.Empty<PayNotice>() });

        await CalismaSekliAsync(ayse, WorkType.FullTime);
        (await ayse.Puantaj.Izin.KisiDuzeniYazAsync(Tarih("2026-06-01"), Hafta())).EnsureSuccessStatusCode();

        (await ayse.HesapAsync(2026, 11)).Notices.Should().Equal(PayNotice.MonthlyHoursBelowSchedule);
    }

    private static async Task CalismaSekliAsync(Hesaplar kisi, WorkType sekil)
    {
        var kart = await kisi.Puantaj.Izin.KartAsync();
        (await kisi.Puantaj.Izin.KartiDuzeltAsync(kart, kart.Employee with { WorkType = sekil })).EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Ücret kişisel veridir: veritabanında şifrelidir; bütün düzeyler açık günlükte ve hata yanıtlarında görünmez.
    /// </summary>
    [Fact]
    public async Task Ucret_VeritabanindaSifreli_GunlugeVeHataYanitinaDusmez()
    {
        var gunluk = new Gunluk();
        var ayse = await HazirAsync();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var izlenen = new Hesaplar(ayse.Puantaj with { Izin = ayse.Puantaj.Izin with { Uygulama = uygulama } });
        await izlenen.Puantaj.YazAsync(Calisma("2026-11-10", 60));

        await TamamAsync(izlenen.UcretYazAsync("2026-11", 9_873_123.45m));
        (await izlenen.HesapAsync(2026, 11)).Total.Should().Be(65_820.82m);
        HttpResponseMessage[] hatalar =
        [
            await izlenen.UcretYazAsync("2026-11", 9_873_123.46m), await izlenen.UcretYazAsync("2026-11", 9_873_123.455m),
            await izlenen.UcretYazAsync("2026-10", -9_873_123.45m),
        ];
        hatalar.Select(h => (int)h.StatusCode).Should().Equal(409, 400, 400);

        // Noktasız rakam aranmaz: kayıt numaralarında ve şifreli metinde rastgele de çıkabilir.
        string[] gizliler = ["9873123.", "9873123,", "9.873.123", "9,873,123", "65820.8", "65820,8", "65.820,8", "65,820.8"];
        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Concat(await Task.WhenAll(hatalar.Select(h => h.Content.ReadAsStringAsync())))
            .ToList();
        yazilanlar.Should().Contain(y => y.Contains("INSERT INTO [EmployeeWages]"), "günlük gerçekten en ayrıntılı düzeyde");
        yazilanlar.Where(y => gizliler.Any(y.Contains)).Should().BeEmpty();
        (await TestSunucusu.OkuAsync<string>(ayse.Puantaj.Izin.Firma.DatabaseName, "SELECT (SELECT * FROM EmployeeWages FOR JSON PATH)"))
            .Should().Contain("AmountProtected").And.NotContainAny(gizliler);
    }

    /// <summary>Anahtarı kaybolan ücret "girilmemiş" sanılmaz; yenisi üstüne yazılabilir.</summary>
    [Fact]
    public async Task SifresiAcilamayanUcret_BelirtilirVeDuzeltilebilir()
    {
        var ayse = await HazirAsync();
        await ayse.Puantaj.YazAsync(Calisma("2026-11-10", 60));
        await TamamAsync(ayse.UcretYazAsync("2026-11", 45_000m));
        await TestSunucusu.CalistirAsync(ayse.Puantaj.Izin.Firma.DatabaseName, "UPDATE EmployeeWages SET AmountProtected = N'bozuk'");

        (await ayse.HesapAsync(2026, 11)).Notices.Should().Equal(PayNotice.WageUnreadable);
        var ucret = (await ayse.UcretlerAsync()).Single();
        ucret.Amount.Should().BeNull();
        await TamamAsync(ayse.UcretYazAsync("2026-11", 45_000m, surum: ucret.Version));
        (await ayse.HesapAsync(2026, 11)).Total.Should().Be(300m);
    }

    /// <summary>Uygulamayı atlayan bir yazma da ay ortasında başlayan kayıt bırakamaz.</summary>
    [Theory]
    [InlineData("INSERT INTO PayRules (TenantId, EffectiveFrom, [Values], CreatedAtUtc, CreatedByUserId) VALUES (1, '2026-11-02', N'{}', SYSUTCDATETIME(), N'd')", "CK_PayRules_Month")]
    [InlineData("INSERT INTO EmployeeWages (TenantId, EmployeeId, EffectiveFrom, AmountProtected, Basis, CreatedAtUtc, CreatedByUserId) SELECT 1, MIN(Id), '2026-11-02', N'x', N'Net', SYSUTCDATETIME(), N'd' FROM Employees", "CK_EmployeeWages_Month")]
    public async Task Veritabani_AnlamsizSatiriAlmaz(string sql, string kisit)
    {
        var ayse = await HazirAsync();

        var yaz = () => TestSunucusu.CalistirAsync(ayse.Puantaj.Izin.Firma.DatabaseName, sql);

        (await yaz.Should().ThrowAsync<Exception>()).WithMessage($"*{kisit}*");
    }

    private static IEnumerable<(PayItem, decimal?, decimal, PayRateSource, decimal?)> Satirlar(EmployeePayDto hesap) =>
        hesap.Lines.Select(s => (s.Rate.Item, s.Quantity, s.Rate.Value, s.Rate.Source, s.Amount));

    private static Task<HttpResponseMessage>[] Yinele(int kez, Func<Task<HttpResponseMessage>> istek) =>
        [.. Enumerable.Range(0, kez).Select(_ => istek())];

    private static async Task YapilirYaDaCakisirAsync(Task<HttpResponseMessage>[] istekler) =>
        (await Task.WhenAll(istekler)).Select(y => y.StatusCode).Should()
            .OnlyContain(d => d == HttpStatusCode.NoContent || d == HttpStatusCode.Conflict)
            .And.Contain(HttpStatusCode.NoContent);

    private static async Task CakisirAsync(Task<HttpResponseMessage> istek)
    {
        var yanit = await istek;
        yanit.StatusCode.Should().Be(HttpStatusCode.Conflict, await yanit.Content.ReadAsStringAsync());
        (await SorunAsync(yanit)).Code.Should().Be("record_changed");
    }

    private async Task<(string Eposta, string Token)> GirisYapmisKisiAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        return (eposta, (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken);
    }

    /// <summary>Hafta içi dokuz saat, hafta sonu tatil; bir personel.</summary>
    private async Task<Hesaplar> HazirAsync()
    {
        var (eposta, token) = await GirisYapmisKisiAsync();
        var puantaj = await new Puantajlar(new Izinler(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token, 0)).PersonelEkleAsync();
        (await puantaj.Izin.DuzenYazAsync(DuzenGunu, Hafta())).StatusCode.Should().Be(HttpStatusCode.OK);
        return new Hesaplar(puantaj);
    }

    private async Task<(Hesaplar Yetkili, Hesaplar Musavir)> IkiRolAsync()
    {
        var yetkili = await HazirAsync();
        var (eposta, token) = await GirisYapmisKisiAsync();
        await fikstur.MusavirYapAsync(yetkili.Puantaj.Izin.Firma.Id, eposta);
        return (yetkili, new Hesaplar(yetkili.Puantaj with { Izin = yetkili.Puantaj.Izin with { Token = token } }));
    }

    private async Task<Hesaplar> MusavirinFirmasiAsync(string ad, string eposta, string token)
    {
        var firma = await fikstur.KuruluFirmaAsync(ad);
        await fikstur.MusavirYapAsync(firma.Id, eposta);
        return new Hesaplar(await new Puantajlar(new Izinler(fikstur, firma, token, 0)).PersonelEkleAsync());
    }
}
