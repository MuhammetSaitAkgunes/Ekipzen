using System.Net;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Tests.Integration.EkKazanc;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Kapanis.Kapanislar;

namespace Ekipzen.Tests.Integration.Bordro;

/// <summary>Müşavir onayı ve çalışanın kendi bordrosu: gerçek SQL Server, gerçek uçlar.</summary>
public sealed class OnayTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    [Fact]
    public async Task KapaliAyinBordrosu_TaslakOlarakHesaplanir_AcikAyinkiHesaplanmaz()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        (await yetkili.AyAsync()).Should().BeEquivalentTo(new { State = PayrollState.MonthOpen, People = Array.Empty<object>(), Fingerprint = (string?)null });

        await yetkili.Kapanis.KapatAsync();

        var ay = await yetkili.AyAsync();
        ay.State.Should().Be(PayrollState.Draft);
        ay.HasOpenItems.Should().BeTrue("müşavirin programıyla karşılaştırılmadı");
        ay.People.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            EmployeeId = yetkili.Personel, GrossPay = 45_000m, Refusals = Array.Empty<string>(), Comparison = ComparisonState.NotEntered,
        });
        ay.People[0].AmountPayable.Should().BeInRange(33_075m, 45_000m, "asgari ücretliden çok, brütten az");
    }

    [Fact]
    public async Task YalnizMusavirOnaylarVeGeriAlir()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var ozet = (await yetkili.AyAsync()).Fingerprint;
        await ReddedilirAsync(yetkili.OnaylaDeneAsync(ozet), HttpStatusCode.Forbidden, "advisor_required");

        var onay = await musavir.OnaylaAsync();

        await ReddedilirAsync(yetkili.GeriAlDeneAsync(onay), HttpStatusCode.Forbidden, "advisor_required");
        (await yetkili.AyAsync()).History.Should().ContainSingle().Which.IsInForce.Should().BeTrue();
    }

    /// <summary>
    /// Kabul ölçütü: çalışan kendi bordrosunu yalnız geçerli bir onay varken görür. Onaydan önce, onay geri alınınca, ay açılınca
    /// ve ay yeniden kapanıp henüz onaylanmamışken hiçbir uçtan göremez.
    /// </summary>
    [Fact]
    public async Task Calisan_KendiBordrosunuYalnizGecerliOnaylaGorur()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var ayse = await yetkili.CalisanAsync();
        await ayse.GoremezAsync();

        var ilk = await musavir.OnaylaAsync();
        (await ayse.BordrolarimAsync()).Should().ContainSingle().Which.Month.Should().Be(Tarih("2026-11-01"));
        (await ayse.BordromDeneAsync()).StatusCode.Should().Be(HttpStatusCode.OK);

        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(ilk));
        await ayse.GoremezAsync();

        await musavir.OnaylaAsync();
        (await ayse.BordrolarimAsync()).Should().ContainSingle();

        await yetkili.Kapanis.GeriAcAsync((await yetkili.Kapanis.AyAsync()).History[0].Id);
        await ayse.GoremezAsync();
        (await musavir.AyAsync()).Should().BeEquivalentTo(new { State = PayrollState.MonthOpen, People = Array.Empty<object>() });

        await yetkili.Kapanis.KapatAsync();
        await ayse.GoremezAsync();
        (await musavir.AyAsync()).History.Should().HaveCount(2).And.OnlyContain(o => !o.IsInForce);
        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(
            Bordrolar.Matrah with { Bonus = 500m }, surum: (await yetkili.KisiAsync()).Entry.Version));
        await musavir.OnaylaAsync();
        (await ayse.BordrolarimAsync()).Should().ContainSingle("düşen onay yenisini engellemez");
    }

    [Fact]
    public async Task Calisan_BaskasininBordrosunuVeFirmayaYazilaniGoremez()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var burak = await yetkili.PersonelAsync("Burak");
        await Hesaplar.TamamAsync(burak.Kapanis.Hesap.UcretYazAsync("2026-11", 77_777m));
        (await yetkili.IcraYazDeneAsync("2026-11-10")).EnsureSuccessStatusCode();
        await yetkili.Kapanis.KapatAsync();
        await yetkili.DokumTutsunAsync();
        await (await yetkili.MusavirAsync()).OnaylaAsync();
        var ayse = await yetkili.CalisanAsync();

        var govde = await (await ayse.BordromDeneAsync()).Content.ReadAsStringAsync();

        govde.Should().Contain("45000").And.NotContain("77777");
        using var kayit = System.Text.Json.JsonDocument.Parse(govde);
        kayit.RootElement.EnumerateObject().Select(o => o.Name).Should().BeEquivalentTo(
            "month", "approvedAtUtc", "premiumDays", "earnings", "grossPay", "premiumBase", "employeePremium", "employeeUnemployment",
            "taxBase", "cumulativeTaxBase", "appliesMinimumWageExemption", "incomeTaxExemption", "incomeTax", "stampTax", "netPay", "garnishmentTotal", "otherDeductions",
            "amountPayable");
        govde.Should().NotContain("Deneme İcra").And.NotContain("2026/1");
    }

    /// <summary>İstisna uygulanmayınca satırları sıfırdır; nedeni müşavire de çalışana da söylenir, yoksa hesap hatası sanılır.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AsgariUcretIstisnasininUygulanipUygulanmadigi_IkiSayfadaDaGelir(bool uygulanir)
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        await Hesaplar.TamamAsync(yetkili.Kapanis.DurumYazAsync("2026-11", Durum with { AppliesMinimumWageExemption = uygulanir }));
        await yetkili.Kapanis.KapatAsync();
        await (await yetkili.MusavirAsync()).OnaylaAsync();

        var bordro = (await yetkili.KisiAsync()).Payslips.Single();
        var benim = await OkuAsync<MyPayslipDto>(await (await yetkili.CalisanAsync()).BordromDeneAsync());

        (bordro.AppliesMinimumWageExemption, bordro.Amounts!.IncomeTaxExemption > 0m).Should().Be((uygulanir, uygulanir));
        (benim.AppliesMinimumWageExemption, benim.IncomeTaxExemption > 0m).Should().Be((uygulanir, uygulanir));
    }

    [Fact]
    public async Task OnaylananBordro_SonrakiDegisiklikleDegismez_YeniOnayYeniDegerleriTasir()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var onay = await musavir.OnaylaAsync();
        var onayli = await yetkili.KisiAsync();
        var surum = onayli.Entry.Version;

        (await yetkili.IcraYazDeneAsync("2026-11-10")).EnsureSuccessStatusCode();
        await Hesaplar.TamamAsync(yetkili.AyarYazAsync(indirim: EmployerDiscount.Manufacturing, surum: (await yetkili.AyarlarAsync())[0].Version));
        (await yetkili.KisiAsync()).Payslips.Should().BeEquivalentTo(onayli.Payslips, "icra ve ayar onaylı bordroya işlemez");
        await ReddedilirAsync(yetkili.GirdiYazAsync(Bordrolar.Matrah with { Bonus = 1m }, surum: surum), HttpStatusCode.Conflict, "payroll_approved");
        await ReddedilirAsync(yetkili.DokumYazAsync([new(StatementLine.NetPay, 1m)]), HttpStatusCode.Conflict, "payroll_approved");

        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onay));
        var taslak = (await yetkili.KisiAsync()).Payslips.Single();
        taslak.Garnishments.Should().ContainSingle().Which.TowardDebt.Should().BePositive();
        taslak.Amounts!.AmountPayable.Should().BeLessThan(onayli.Payslips.Single().Amounts!.AmountPayable);
        (await yetkili.AyAsync()).History[0].Withdrawal!.Reason.Should().Be("Avans eklenecek");
    }

    [Fact]
    public async Task Onay_GorulenBordroyaVerilir()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var gorulen = (await musavir.AyAsync()).Fingerprint;
        await Hesaplar.TamamAsync(yetkili.GirdiYazAsync(
            Bordrolar.Matrah with { OtherDeductions = 500m }, surum: (await yetkili.KisiAsync()).Entry.Version));

        await ReddedilirAsync(musavir.OnaylaDeneAsync(gorulen), HttpStatusCode.Conflict, "record_changed");
        await ReddedilirAsync(
            musavir.OnaylaDeneAsync((await musavir.AyAsync()).Fingerprint, acikKalemlerle: false), HttpStatusCode.Conflict, "payroll_has_open_items");
        await musavir.DokumTutsunAsync();
        await Hesaplar.TamamAsync(musavir.OnaylaDeneAsync((await musavir.AyAsync()).Fingerprint, acikKalemlerle: false));
    }

    [Fact]
    public async Task KapaliOlmayanVeHesaplanamayanAy_Onaylanamaz()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        var musavir = await yetkili.MusavirAsync();
        await ReddedilirAsync(musavir.OnaylaDeneAsync("x"), HttpStatusCode.Conflict, "month_not_closed");

        await yetkili.Kapanis.KapatAsync("2025-11");
        var ay = await musavir.AyAsync("2025-11");
        ay.UnsupportedMonth.Should().NotBeNullOrEmpty();
        ay.Fingerprint.Should().BeNull();
        await ReddedilirAsync(musavir.OnaylaDeneAsync("x", ay: "2025-11"), HttpStatusCode.Conflict, "payroll_not_calculated");
    }

    [Fact]
    public async Task YinelenenOnayVeGeriAlma_BirKezYazilir()
    {
        var (_, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var (ozet, gonderim) = ((await musavir.AyAsync()).Fingerprint, Guid.NewGuid());
        await Hesaplar.TamamAsync(musavir.OnaylaDeneAsync(ozet, gonderim: gonderim));
        await Hesaplar.TamamAsync(musavir.OnaylaDeneAsync(ozet, gonderim: gonderim));
        await ReddedilirAsync(musavir.OnaylaDeneAsync(ozet), HttpStatusCode.Conflict, "payroll_approved");

        var onay = (await musavir.AyAsync()).History.Should().ContainSingle().Which.Id;
        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onay));
        await Hesaplar.TamamAsync(musavir.GeriAlDeneAsync(onay));
        await ReddedilirAsync(musavir.GeriAlDeneAsync(onay, "Başka"), HttpStatusCode.Conflict, "record_changed");
        await ReddedilirAsync(musavir.GeriAlDeneAsync(onay, " "), HttpStatusCode.BadRequest);
        await ReddedilirAsync(musavir.GeriAlDeneAsync(onay + 100), HttpStatusCode.NotFound);
        await ReddedilirAsync(musavir.OnaylaDeneAsync(ozet, gonderim: gonderim), HttpStatusCode.Conflict, "record_changed");
    }

    /// <summary>Aynı sayılarla yeniden kapanan ay da yeni bir kapanıştır; önceki kapanışa bakılarak verilen onay ona geçmez.</summary>
    [Fact]
    public async Task YenidenKapananAy_OncekiGorulenleOnaylanamaz()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var gorulen = await musavir.AyAsync();
        await yetkili.Kapanis.GeriAcAsync((await yetkili.Kapanis.AyAsync()).History[0].Id);
        await yetkili.Kapanis.KapatAsync();

        (await musavir.AyAsync()).People.Should().BeEquivalentTo(gorulen.People);
        await ReddedilirAsync(musavir.OnaylaDeneAsync(gorulen.Fingerprint), HttpStatusCode.Conflict, "record_changed");
    }

    /// <summary>Kabul ölçütü: satırlar veritabanında karışsa bile kimse başkasının bordrosunu görmez, tutar yerine hata döner.</summary>
    [Fact]
    public async Task BaskasininYaDaBozukKayit_Acilmaz()
    {
        var yetkili = await Bordrolar.HazirAsync(fikstur);
        await yetkili.PersonelAsync("Burak");
        await yetkili.Kapanis.KapatAsync();
        var musavir = await yetkili.MusavirAsync();
        await musavir.OnaylaAsync();
        var ayse = await yetkili.CalisanAsync();
        (await ayse.BordromDeneAsync()).EnsureSuccessStatusCode();

        foreach (var kayit in new[] { "(SELECT MAX(RecordProtected) FROM ApprovedPayslips b WHERE b.EmployeeId <> a.EmployeeId)", "N'bozuk'" })
        {
            await TestSunucusu.CalistirAsync(yetkili.Kapanis.Veritabani, $"""
                DISABLE TRIGGER TR_ApprovedPayslips_Immutable ON ApprovedPayslips;
                UPDATE a SET RecordProtected = {kayit} FROM ApprovedPayslips a WHERE EmployeeId = {yetkili.Personel};
                ENABLE TRIGGER TR_ApprovedPayslips_Immutable ON ApprovedPayslips;
                """);

            await ReddedilirAsync(ayse.BordromDeneAsync(), HttpStatusCode.Conflict, "payroll_unreadable");
            await ReddedilirAsync(musavir.AyDeneAsync(), HttpStatusCode.Conflict, "payroll_unreadable");
        }
    }

    /// <summary>Uygulama hatalı olsa da veritabanı donmuş bordroyu değiştirtmez.</summary>
    [Theory]
    [InlineData("UPDATE ApprovedPayslips SET RecordProtected = N'x'")]
    [InlineData("DELETE FROM ApprovedPayslips")]
    [InlineData("UPDATE ApprovedPayrolls SET ApprovedByName = N'Başkası'")]
    [InlineData("DELETE FROM ApprovedPayrolls")]
    [InlineData("UPDATE ApprovedPayrolls SET WithdrawnAtUtc = SYSUTCDATETIME()")]
    public async Task DonmusBordro_VeritabanindaDegistirilemez(string sql)
    {
        var (_, musavir) = await Bordrolar.KapaliAsync(fikstur);
        await musavir.OnaylaAsync();

        await FluentActions.Awaiting(() => TestSunucusu.CalistirAsync(musavir.Kapanis.Veritabani, sql)).Should().ThrowAsync<SqlException>();
        (await musavir.AyAsync()).State.Should().Be(PayrollState.Approved);
    }
}
