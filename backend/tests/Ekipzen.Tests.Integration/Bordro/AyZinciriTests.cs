using System.Net;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using static Ekipzen.Tests.Integration.Kapanis.Kapanislar;
using static Ekipzen.Tests.Integration.Puantaj.Puantajlar;

namespace Ekipzen.Tests.Integration.Bordro;

/// <summary>Ayın girdileri, önceki aydan devredenler ve müşavirin programıyla karşılaştırma.</summary>
public sealed class AyZinciriTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    /// <summary>
    /// Kabul ölçütü: matrah önceki ayın onaylı bordrosundan devreder; o bordro yoksa ya da düştüyse sessizce sıfır alınmaz.
    /// </summary>
    [Fact]
    public async Task Matrah_OncekiAyinOnayliBordrosundanDevreder_OnayDusunceEksikAySoylenir()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur, Bordrolar.Ekim);
        var musavir = await yetkili.MusavirAsync();
        await yetkili.Kapanis.KapatAsync(Bordrolar.Ekim);
        await yetkili.Kapanis.KapatAsync();
        (await RetAsync(yetkili)).Should().ContainSingle().Which.Should().Contain("Ekim 2026").And.Contain("matrah");

        var onay = await musavir.OnaylaAsync(Bordrolar.Ekim);
        var ekim = (await yetkili.KisiAsync(Bordrolar.Ekim)).Payslips.Single().Amounts!;
        var kasim = (await yetkili.KisiAsync()).Payslips.Single();
        kasim.TaxBasesFrom.Should().Be(TaxBaseSource.EarlierPayroll);
        kasim.Amounts!.CumulativeTaxBase.Should().Be(ekim.CumulativeTaxBase + kasim.Amounts.TaxBase);

        await musavir.OnaylaAsync();
        (await yetkili.AyAsync()).HasLostBasis.Should().BeFalse();
        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onay, ay: Bordrolar.Ekim));

        var dayanaksiz = await yetkili.AyAsync();
        (dayanaksiz.State, dayanaksiz.HasLostBasis).Should().Be((PayrollState.Approved, true));
        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(dayanaksiz.History[0].Id));
        (await RetAsync(yetkili)).Should().ContainSingle().Which.Should().Contain("Ekim 2026");
    }

    /// <summary>
    /// Kabul ölçütü: önceki bir ay değişince ondan sonraki bütün aylar uyarır, taslak da. Eskimiş matrahla hesaplanan bordro,
    /// dökümle tutsa bile görüldüğü işaretlenmeden onaylanamaz.
    /// </summary>
    [Fact]
    public async Task OncekiAyYenidenOnaylaninca_ZincirinButunHalkalariVeTaslakUyarir()
    {
        const string Agustos = "2026-08";
        var yetkili = await Bordrolar.HazirAsync(fikstur, Agustos);
        var musavir = await yetkili.MusavirAsync();
        var onaylar = new Dictionary<string, int>();
        foreach (var ay in new[] { Agustos, "2026-09", Bordrolar.Ekim, Bordrolar.Kasim })
        {
            await yetkili.Kapanis.KapatAsync(ay);
            onaylar[ay] = await musavir.OnaylaAsync(ay);
        }

        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onaylar[Agustos], ay: Agustos));
        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(
            Bordrolar.MatrahOf(Agustos) with { Bonus = 50_000m }, Agustos, (await yetkili.KisiAsync(Agustos)).Entry.Version));
        await musavir.OnaylaAsync(Agustos);

        (await yetkili.AyAsync(Agustos)).HasLostBasis.Should().BeFalse();
        (await yetkili.AyAsync(Bordrolar.Ekim)).HasLostBasis.Should().BeTrue();
        (await yetkili.AyAsync()).HasLostBasis.Should().BeTrue("zincirin başındaki ağustos değişti");
        (await yetkili.KisiAsync()).Payslips.Single().Notices.Should().Equal(PayslipNotice.BasesOutdated);

        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onaylar[Bordrolar.Kasim]));
        await yetkili.DokumTutsunAsync();
        var taslak = await yetkili.AyAsync();
        (taslak.State, taslak.HasLostBasis, taslak.HasOpenItems).Should().Be((PayrollState.Draft, true, true));
        taslak.People.Single().Notices.Should().Equal(PayslipNotice.BasesOutdated);
        await ReddedilirAsync(
            musavir.OnaylaDeneAsync(taslak.Fingerprint, acikKalemlerle: false), HttpStatusCode.Conflict, "payroll_has_open_items");

        foreach (var ay in new[] { "2026-09", Bordrolar.Ekim })
        {
            await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onaylar[ay], ay: ay));
            await musavir.OnaylaAsync(ay);
        }

        (await yetkili.AyAsync()).HasLostBasis.Should().BeFalse();
    }

    /// <summary>
    /// Kabul ölçütü: önceki ayın icra toplamı sonradan düzeltilince onaylı kasım uyarır, yoksa borçtan fazla kesinti fark edilmezdi.
    /// Toplamı kendine elle yazılmış ekim uyarmaz.
    /// </summary>
    [Fact]
    public async Task IcraToplami_SonradanDegisince_SonrakiOnayliAyUyarir()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur, Bordrolar.Ekim);
        (await yetkili.IcraYazDeneAsync("2026-09-05")).EnsureSuccessStatusCode();
        await yetkili.Kapanis.KapatAsync(Bordrolar.Ekim);
        await yetkili.Kapanis.KapatAsync();
        var musavir = await yetkili.MusavirAsync();
        var icra = (await yetkili.KisiAsync(Bordrolar.Ekim)).Debts.Single().GarnishmentId;
        var ekim = await EkimiOnaylaAsync(kesilen: 1_000m);
        await musavir.OnaylaAsync();
        (await yetkili.AyAsync()).HasLostBasis.Should().BeFalse();

        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(ekim, ay: Bordrolar.Ekim));
        (await yetkili.AyAsync()).HasLostBasis.Should().BeTrue();
        await EkimiOnaylaAsync(kesilen: 19_000m);

        (await yetkili.AyAsync(Bordrolar.Ekim)).HasLostBasis.Should().BeFalse();
        (await yetkili.AyAsync()).HasLostBasis.Should().BeTrue("matrah aynı, ama borç ekimde bitti");
        (await yetkili.KisiAsync()).Payslips.Single().Notices.Should().Equal(PayslipNotice.BasesOutdated);

        async Task<int> EkimiOnaylaAsync(decimal kesilen)
        {
            await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(
                Bordrolar.MatrahOf(Bordrolar.Ekim) with { PaidDebts = [new(icra, kesilen)] }, Bordrolar.Ekim,
                (await yetkili.KisiAsync(Bordrolar.Ekim)).Entry.Version));
            return await musavir.OnaylaAsync(Bordrolar.Ekim);
        }
    }

    /// <summary>Aylar sırasız onaylanınca prim devri uyarısı bugüne göredir: ekim tavanı aşınca çıkar, sorunsuz onaylanınca kalkar.</summary>
    [Theory]
    [InlineData(400_000, true)]
    [InlineData(1_000, false)]
    public async Task PrimDevri_OnayliAydaBuguneGoreSoylenir(int ikramiye, bool uyarir)
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(Bordrolar.MatrahOf(Bordrolar.Ekim) with { Bonus = ikramiye }, Bordrolar.Ekim));
        // Ekim'in onaylanabilmesi için hesaplanan başka biri gerekir.
        await Hesaplar.TamamAsync(new Bordrolar(await yetkili.Kapanis.PersonelAsync("Burak"))
            .GirdiYazAsync(Bordrolar.MatrahOf(Bordrolar.Ekim), Bordrolar.Ekim));
        await yetkili.Kapanis.KapatAsync(Bordrolar.Ekim);
        await yetkili.Kapanis.KapatAsync();
        var musavir = await yetkili.MusavirAsync();
        await musavir.OnaylaAsync();
        (await yetkili.KisiAsync()).Payslips.Single().Notices.Should().Contain(PayslipNotice.PremiumCarryUnknown);

        await musavir.OnaylaAsync(Bordrolar.Ekim);

        (await yetkili.KisiAsync()).Payslips.Single().Notices.Contains(PayslipNotice.PremiumCarryUnknown).Should().Be(uyarir);
    }

    /// <summary>Kasım elle yazılan matrahla onaylandıktan sonra ekim başka bir toplamla onaylanırsa kasım uyarır; tutuyorsa uyarmaz.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(51_000, true)]
    public async Task ElleYazilanMatrah_SonradanOnaylananAylaCelisirse_Uyarir(int fazla, bool uyarir)
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var ekimin = Bordrolar.MatrahOf(Bordrolar.Ekim);
        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(ekimin with { TaxBaseBefore = ekimin.TaxBaseBefore + fazla }, Bordrolar.Ekim));
        await yetkili.Kapanis.KapatAsync(Bordrolar.Ekim);
        await yetkili.Kapanis.KapatAsync();
        var musavir = await yetkili.MusavirAsync();
        await musavir.OnaylaAsync();
        (await yetkili.AyAsync()).HasLostBasis.Should().BeFalse();

        await musavir.OnaylaAsync(Bordrolar.Ekim);

        (await yetkili.AyAsync()).HasLostBasis.Should().Be(uyarir);
    }

    /// <summary>Onaysız aya yazılmış büyük ikramiye unutulmaz: tavanı aşan kısmı bu ayın primine girebilir.</summary>
    [Fact]
    public async Task OnaysizAyaYazilanIkramiye_SonrakiAydaSoylenir()
    {
        var (yetkili, _) = await Bordrolar.KapaliAsync(fikstur);
        (await yetkili.KisiAsync()).Payslips.Single().Notices.Should().BeEmpty();

        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(new MonthlyPayValues { Bonus = 400_000m }, Bordrolar.Ekim));

        (await yetkili.KisiAsync()).Payslips.Single().Notices.Should().Equal(PayslipNotice.PremiumCarryUnknown);
    }

    /// <summary>Ay geri açılınca onayı da düşer; ondan devreden matrah da kalmaz.</summary>
    [Fact]
    public async Task OncekiAyGeriAcilinca_MatrahiDevretmez()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur, Bordrolar.Ekim);
        var ekim = await yetkili.Kapanis.KapatAsync(Bordrolar.Ekim);
        await yetkili.Kapanis.KapatAsync();
        await (await yetkili.MusavirAsync()).OnaylaAsync(Bordrolar.Ekim);
        (await RetAsync(yetkili)).Should().BeEmpty();

        await yetkili.Kapanis.GeriAcAsync(ekim, Bordrolar.Ekim);

        (await RetAsync(yetkili)).Should().ContainSingle().Which.Should().Contain("Ekim 2026");
    }

    [Fact]
    public async Task IcraKesintisi_OnayliAylardanBirikir_ArayaBilinmeyenAyGirerseSorulur()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur, Bordrolar.Ekim);
        (await yetkili.IcraYazDeneAsync("2026-09-05", borc: 12_000m)).EnsureSuccessStatusCode();
        await yetkili.Kapanis.KapatAsync(Bordrolar.Ekim);
        var musavir = await yetkili.MusavirAsync();
        var eksik = await yetkili.KisiAsync(Bordrolar.Ekim);
        eksik.Payslips.Single().Refusals.Should().ContainSingle().Which.Should().Contain("Eylül 2026").And.Contain("icra");
        var icra = eksik.Debts.Should().ContainSingle().Which.GarnishmentId;

        await Hesaplar.TamamAsync(
            yetkili.GirdiYazAsync(Bordrolar.MatrahOf(Bordrolar.Ekim) with { PaidDebts = [new(icra, 1_000m)] }, Bordrolar.Ekim, eksik.Entry.Version));
        await musavir.OnaylaAsync(Bordrolar.Ekim);
        var ekim = (await yetkili.KisiAsync(Bordrolar.Ekim)).Payslips.Single().Garnishments.Single();
        ekim.PaidBefore.Should().Be(1_000m);
        ekim.TowardDebt.Should().BePositive();

        await yetkili.Kapanis.KapatAsync();
        var kasim = (await yetkili.KisiAsync()).Payslips.Single().Garnishments.Single();
        kasim.PaidBefore.Should().Be(1_000m + ekim.TowardDebt);
        kasim.TowardDebt.Should().Be(12_000m - kasim.PaidBefore < ekim.TowardDebt ? 12_000m - kasim.PaidBefore : kasim.TowardDebt);
    }

    [Fact]
    public async Task Girdiler_HesabaGirer_SurumuEskiyenYazma_Reddedilir()
    {
        var (yetkili, _) = await Bordrolar.KapaliAsync(fikstur);
        var once = (await yetkili.KisiAsync()).Payslips.Single().Amounts!;
        var surum = (await yetkili.KisiAsync()).Entry.Version;
        var girdi = Bordrolar.Matrah with { Bonus = 5_000m, TransportAllowance = 1_000m, OtherDeductions = 750m };

        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(girdi, surum: surum));
        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(girdi, surum: surum));
        await ReddedilirAsync(yetkili.GirdiYazAsync(girdi with { Bonus = 1m }, surum: surum), HttpStatusCode.Conflict, "record_changed");
        await ReddedilirAsync(yetkili.GirdiYazAsync(girdi with { Bonus = 1m }), HttpStatusCode.Conflict, "record_changed");

        var sonra = await yetkili.KisiAsync();
        sonra.Entry.Values.Should().BeEquivalentTo(girdi);
        sonra.Payslips.Single().Amounts!.GrossPay.Should().Be(once.GrossPay + 6_000m);
        sonra.Payslips.Single().Amounts!.OtherDeductions.Should().Be(750m);
    }

    public static TheoryData<MonthlyPayValues> BozukGirdiler => new(
        new MonthlyPayValues { Bonus = -1m },
        new MonthlyPayValues { OtherDeductions = 1.234m },
        new MonthlyPayValues { TransportAllowance = 10_000_001m },
        new MonthlyPayValues { TaxBaseBefore = 1m },
        new MonthlyPayValues { PaidDebts = [new(1, 1m), new(1, 2m)] },
        new MonthlyPayValues { PaidDebts = [new(999, 1m)] });

    [Theory]
    [MemberData(nameof(BozukGirdiler))]
    public async Task BozukGirdi_Reddedilir(MonthlyPayValues girdi)
    {
        var ayse = new Bordrolar(await HazirAsync(fikstur));

        await ReddedilirAsync(ayse.GirdiYazAsync(girdi), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BaskasininIcraDosyasi_KisininGirdisineYazilamaz()
    {
        var ayse = await Bordrolar.HazirAsync(fikstur);
        (await ayse.IcraYazDeneAsync("2026-09-05")).EnsureSuccessStatusCode();
        var icra = (await ayse.KisiAsync()).Debts.Single().GarnishmentId;

        await ReddedilirAsync(
            new Bordrolar(await ayse.Kapanis.PersonelAsync("Burak")).GirdiYazAsync(Bordrolar.Matrah with { PaidDebts = [new(icra, 1m)] }),
            HttpStatusCode.BadRequest);
    }

    /// <summary>Kabul ölçütü: beş kuruşa kadar fark görmezden gelinir, fazlası kalemiyle gösterilir.</summary>
    [Theory]
    [InlineData("0.05", ComparisonState.Matches, 0)]
    [InlineData("-0.05", ComparisonState.Matches, 0)]
    [InlineData("0.06", ComparisonState.Differs, 1)]
    public async Task Dokum_KalemKalemKarsilastirilir(string fark, ComparisonState beklenen, int farkli)
    {
        var (yetkili, _) = await Bordrolar.KapaliAsync(fikstur);

        await yetkili.DokumTutsunAsync(netFarki: decimal.Parse(fark, System.Globalization.CultureInfo.InvariantCulture));

        (await yetkili.AyAsync()).People.Single().Should().BeEquivalentTo(new { Comparison = beklenen, Differences = farkli });
        (await yetkili.KisiAsync()).Payslips.Single().Comparison.Count(k => k.Differs).Should().Be(farkli);
    }

    [Fact]
    public async Task HesaplanamayanKisi_NedenleriyleListelenir_OtekilerHesaplanir()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var can = new Bordrolar(new(await yetkili.Kapanis.Hesap.PersonelEkleAsync("2026-11-02", "Can")));
        await yetkili.Kapanis.KapatAsync();

        var ay = await yetkili.AyAsync();
        ay.People.Single(k => k.EmployeeId == yetkili.Personel).Refusals.Should().BeEmpty();
        var eksik = ay.People.Single(k => k.EmployeeId == can.Personel);
        eksik.GrossPay.Should().BeNull();
        eksik.Comparison.Should().Be(ComparisonState.NotCalculated);
        eksik.Refusals.Should().Contain(n => n.Contains("Ücret")).And.Contain(n => n.Contains("Sigorta durumu"));

        await (await yetkili.MusavirAsync()).OnaylaAsync();
        await (await can.CalisanAsync()).GoremezAsync();
    }

    [Fact]
    public async Task YemekParasi_FirmaAyariOlmadanHesaplanmaz_AyarAyaGoreGecerlidir()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        await Hesaplar.TamamAsync(yetkili.Kapanis.Hesap.KuralYazAsync(true, "2026-01", null, (PayItem.DailyMeal, 400m)));
        await Hesaplar.TamamAsync(yetkili.AyarYazAsync("2026-11", MealPayment.Cash));
        var ayarlar = await yetkili.AyarlarAsync();
        ayarlar.Select(a => (a.EffectiveFrom.Month, a.MealPayment)).Should().Equal((11, MealPayment.Cash), (1, MealPayment.Card));
        await yetkili.Kapanis.KapatAsync();

        var nakit = (await yetkili.KisiAsync()).Payslips.Single().Amounts!;
        nakit.Earnings.Should().Contain(k => k.Kind == EarningKind.Meal && k.Amount > 0m);
        await Hesaplar.TamamAsync(yetkili.AyarSilAsync(ayarlar[0]));
        (await yetkili.AyAsync()).Settings!.MealPayment.Should().Be(MealPayment.Card);

        await Hesaplar.TamamAsync(yetkili.AyarSilAsync(ayarlar[1]));
        (await yetkili.AyAsync()).Settings.Should().BeNull();
        (await yetkili.KisiAsync()).Payslips.Single().Refusals.Should().NotBeEmpty();
        await ReddedilirAsync(yetkili.AyarYazAsync(yemek: null), HttpStatusCode.BadRequest);
        await ReddedilirAsync(yetkili.AyarYazAsync(yemek: MealPayment.Unspecified), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BordroAyari_IkiKisininDuzeltmesiBirbiriniEzmez()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var okunan = (await yetkili.AyarlarAsync()).Single();
        await Hesaplar.TamamAsync(yetkili.AyarYazAsync(yemek: MealPayment.Cash, surum: okunan.Version));

        await ReddedilirAsync(
            yetkili.AyarYazAsync(indirim: EmployerDiscount.None, surum: okunan.Version), HttpStatusCode.Conflict, "record_changed");
        await ReddedilirAsync(yetkili.AyarYazAsync(indirim: EmployerDiscount.None), HttpStatusCode.Conflict, "record_changed");
        await ReddedilirAsync(yetkili.AyarSilAsync(okunan), HttpStatusCode.Conflict, "record_changed");
        (await yetkili.AyarlarAsync()).Single().MealPayment.Should().Be(MealPayment.Cash);
    }

    /// <summary>Şifresi açılamayan girdi yok sayılmaz: sessizce eksik hesap yerine hata döner.</summary>
    [Fact]
    public async Task AcilamayanGirdi_BosSayilmaz()
    {
        var (yetkili, _) = await Bordrolar.KapaliAsync(fikstur);
        await TestSunucusu.CalistirAsync(yetkili.Kapanis.Veritabani, "UPDATE MonthlyPayRecords SET ValuesProtected = N'bozuk'");

        await ReddedilirAsync(yetkili.AyDeneAsync(), HttpStatusCode.Conflict, "payroll_unreadable");
    }

    private static async Task<IReadOnlyList<string>> RetAsync(Bordrolar kisi) => (await kisi.KisiAsync()).Payslips.Single().Refusals;
}
