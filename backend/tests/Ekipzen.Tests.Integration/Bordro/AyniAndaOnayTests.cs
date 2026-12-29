using System.Net;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.Bordro;

/// <summary>Bordro onayıyla tam aynı anda gelen istekler. Sonuç her zaman, birinin ötekinden önce geldiği sonuçtur.</summary>
public sealed class AyniAndaOnayTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const int Tur = 8;

    [Fact]
    public async Task IkiMusavirAyniAndaOnaylar_TekOnayKalir()
    {
        var (_, birinci) = await Bordrolar.KapaliAsync(fikstur);
        var ikinci = await birinci.MusavirAsync();
        for (var tur = 1; tur <= Tur; tur++)
        {
            var ozet = (await birinci.AyAsync()).Fingerprint;
            var gonderim = Guid.NewGuid();

            var yanitlar = await Task.WhenAll(
                birinci.OnaylaDeneAsync(ozet), ikinci.OnaylaDeneAsync(ozet, gonderim: gonderim), ikinci.OnaylaDeneAsync(ozet, gonderim: gonderim));

            var ay = await birinci.AyAsync();
            ay.State.Should().Be(PayrollState.Approved);
            ay.History.Should().HaveCount(tur);
            yanitlar.Select(y => (int)y.StatusCode).Should().Contain(204).And.Contain(409).And.OnlyContain(d => d == 204 || d == 409);
            yanitlar[1].StatusCode.Should().Be(yanitlar[2].StatusCode, "çift tıklama tek onaydır");

            var geriAlma = await Task.WhenAll(
                birinci.GeriAlDeneAsync(ay.History[0].Id, "Birinci"), ikinci.GeriAlDeneAsync(ay.History[0].Id, "İkinci"));
            geriAlma.Select(y => (int)y.StatusCode).Order().Should().Equal(204, 409);
        }
    }

    /// <summary>Kabul ölçütü: ay geri açılırken onay gelirse, geçerli bir onayla açık bir ay yan yana kalamaz.</summary>
    [Fact]
    public async Task OnaylarkenAyGeriAcilir_AcikAyinGecerliOnayiOlmaz()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        for (var tur = 0; tur < Tur; tur++)
        {
            var ozet = (await musavir.AyAsync()).Fingerprint;
            var kapanis = (await yetkili.Kapanis.AyAsync()).History[0].Id;

            var yanitlar = await Task.WhenAll(musavir.OnaylaDeneAsync(ozet), yetkili.Kapanis.GeriAcDeneAsync(kapanis));

            yanitlar[1].StatusCode.Should().Be(HttpStatusCode.NoContent);
            ((int)yanitlar[0].StatusCode).Should().BeOneOf(204, 409);
            var ay = await musavir.AyAsync();
            ay.State.Should().Be(PayrollState.MonthOpen);
            ay.History.Should().NotContain(o => o.IsInForce);
            await calisan.GoremezAsync();
            await yetkili.Kapanis.KapatAsync();
            (await musavir.AyAsync()).State.Should().Be(PayrollState.Draft, "yeniden kapanan ay yeniden onay ister");
        }
    }

    /// <summary>Onay sırasında girdi, icra ya da firma ayarı yazılırsa: ya onaydan önce yazılır ve onay düşer, ya sonra.</summary>
    [Fact]
    public async Task OnaylarkenGelenYazmalar_OnaylananKaydiDegistiremez()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        for (var tur = 1; tur <= Tur; tur++)
        {
            var gorulen = await musavir.AyAsync();
            var surum = (await yetkili.KisiAsync()).Entry.Version;
            var ayar = (await yetkili.AyarlarAsync())[0];

            var yanitlar = await Task.WhenAll(
                musavir.OnaylaDeneAsync(gorulen.Fingerprint),
                yetkili.GirdiYazAsync(Bordrolar.Matrah with { Bonus = 100m * tur }, surum: surum),
                yetkili.IcraYazDeneAsync(borc: 1_000m * tur),
                yetkili.AyarYazAsync(indirim: tur % 2 == 0 ? Domain.Payroll.EmployerDiscount.General : Domain.Payroll.EmployerDiscount.Manufacturing, surum: ayar.Version));

            yanitlar.Select(y => (int)y.StatusCode).Should().OnlyContain(d => d == 200 || d == 201 || d == 204 || d == 409);
            var ay = await musavir.AyAsync();
            if (!yanitlar[0].IsSuccessStatusCode)
            {
                ay.State.Should().Be(PayrollState.Draft);
                continue;
            }

            ay.People.Should().BeEquivalentTo(gorulen.People, "onaylanan, ekranda görülen bordrodur");
            yanitlar[1].StatusCode.Should().Be(HttpStatusCode.Conflict, "girdi önce yazılsaydı özet değişirdi, sonra ise ay onaylı");
            (await musavir.GeriAlDeneAsync(ay.History[0].Id)).EnsureSuccessStatusCode();
        }
    }

    /// <summary>
    /// Hesap sürerken ay açılamaz: onay kilidi tutarken geri açma bekler. Onayın sürdüğü an, onay satırına konan bir tetikleyiciyle
    /// uzatılır.
    /// </summary>
    [Fact]
    public async Task SurenOnay_GeriAcmayiBekletir()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var ozet = (await musavir.AyAsync()).Fingerprint;
        var kapanis = (await yetkili.Kapanis.AyAsync()).History[0].Id;
        await TestSunucusu.CalistirAsync(yetkili.Kapanis.Veritabani, """
            CREATE TRIGGER [TR_Deneme] ON [ApprovedPayrolls] AFTER INSERT AS
            BEGIN
                DECLARE @i int = 0;
                WHILE @i < 200 AND NOT EXISTS (SELECT 1 FROM sys.dm_tran_locks
                    WHERE resource_type = 'APPLICATION' AND resource_database_id = DB_ID() AND request_status = 'WAIT')
                BEGIN
                    SET @i += 1;
                    WAITFOR DELAY '00:00:00.050';
                END
            END
            """);

        var onay = musavir.OnaylaDeneAsync(ozet);
        while (!onay.IsCompleted && await TestSunucusu.OkuAsync<int>(yetkili.Kapanis.Veritabani, """
            SELECT COUNT(*) FROM sys.dm_tran_locks
            WHERE resource_type = 'APPLICATION' AND resource_database_id = DB_ID() AND request_mode = 'X' AND request_status = 'GRANT'
            """) == 0)
        {
            await Task.Delay(20);
        }

        (await yetkili.Kapanis.GeriAcDeneAsync(kapanis)).EnsureSuccessStatusCode();

        (await onay).StatusCode.Should().Be(HttpStatusCode.NoContent, "onay, ay daha kapalıyken bitti");
        var ay = await musavir.AyAsync();
        (ay.State, ay.History[0].IsInForce).Should().Be((PayrollState.MonthOpen, false));
    }

    /// <summary>
    /// Bordroyu değiştiren her işlem ay kilidini bekler: sürmekte olan bir onayın ya da kapanışın ortasına giremez. Kilidi tutan
    /// oturum, bekleyen biri çıkana kadar bırakmaz; kimse beklemezse hata verir.
    /// </summary>
    [Fact]
    public async Task BordroyuDegistirenIslemler_AyKilidiniBekler()
    {
        var (yetkili, musavir) = await Bordrolar.KapaliAsync(fikstur);
        var girdi = (await yetkili.KisiAsync()).Entry.Version;
        await BekletirAsync(() => yetkili.GirdiYazAsync(Bordrolar.Matrah with { Bonus = 1m }, surum: girdi));
        await BekletirAsync(() => yetkili.DokumYazAsync([new(Domain.Payroll.Payslips.StatementLine.NetPay, 1m)]));
        await BekletirAsync(() => yetkili.AyarYazAsync("2026-11"));
        await BekletirAsync(async () => await yetkili.AyarSilAsync((await yetkili.AyarlarAsync())[0]));
        await BekletirAsync(async () => await musavir.OnaylaDeneAsync((await musavir.AyAsync()).Fingerprint));
        await BekletirAsync(async () => await musavir.GeriAlDeneAsync((await musavir.AyAsync()).History[0].Id));

        async Task BekletirAsync(Func<Task<HttpResponseMessage>> istek)
        {
            var kilit = TestSunucusu.CalistirAsync(yetkili.Kapanis.Veritabani, """
                BEGIN TRAN;
                EXEC sp_getapplock @Resource = N'Ekipzen.Months', @LockMode = N'Exclusive', @LockOwner = N'Transaction';
                DECLARE @i int = 0;
                WHILE NOT EXISTS (SELECT 1 FROM sys.dm_tran_locks
                    WHERE resource_type = 'APPLICATION' AND resource_database_id = DB_ID() AND request_status = 'WAIT')
                BEGIN
                    SET @i += 1;
                    IF @i > 100 THROW 51000, N'Kilidi bekleyen olmadı.', 1;
                    WAITFOR DELAY '00:00:00.050';
                END
                COMMIT;
                """);
            while (!kilit.IsCompleted && await TestSunucusu.OkuAsync<int>(yetkili.Kapanis.Veritabani,
                "SELECT COUNT(*) FROM sys.dm_tran_locks WHERE resource_type = 'APPLICATION' AND resource_database_id = DB_ID()") == 0)
            {
                await Task.Delay(20);
            }

            (await istek()).StatusCode.Should().Be(HttpStatusCode.NoContent);
            await kilit;
        }
    }
}
