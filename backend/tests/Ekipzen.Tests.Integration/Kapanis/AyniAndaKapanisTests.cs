using System.Net;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Tests.Integration.Firma;
using FluentAssertions;
using static Ekipzen.Tests.Integration.Izin.Izinler;
using static Ekipzen.Tests.Integration.Kapanis.Kapanislar;
using static Ekipzen.Tests.Integration.Puantaj.Puantajlar;

namespace Ekipzen.Tests.Integration.Kapanis;

/// <summary>Kapanışla tam aynı anda gelen istekler. Sonuç her zaman, birinin ötekinden önce geldiği sonuçtur.</summary>
public sealed class AyniAndaKapanisTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const int Tur = 8;

    /// <summary>
    /// Kabul ölçütü: ay kapatılırken yazma gelirse ya ay kapanmaz ya yazma reddedilir. Yazılan bir şey donmuş kayıtta eksik kalamaz.
    /// </summary>
    [Fact]
    public async Task KapatirkenGelenYazmalar_YaKaydaGirerYaReddedilir()
    {
        var ayse = await HazirAsync(fikstur);
        var burak = await ayse.PersonelAsync("Burak");
        for (var tur = 0; tur < Tur; tur++)
        {
            var gorulen = (await ayse.AyAsync()).Fingerprint;
            var gun = new DateOnly(2026, 11, 2).AddDays(tur);
            Func<Task<HttpResponseMessage>>[] istekler =
            [
                () => ayse.Puantaj.YazDeneAsync(Calisma($"{gun:yyyy-MM-dd}", 60)),
                () => burak.Puantaj.YazDeneAsync(Calisma($"{gun:yyyy-MM-dd}", 30)),
                () => ayse.KapatDeneAsync(ozet: gorulen),
                () => burak.Hesap.UcretYazAsync($"2026-{(tur % 11) + 1:00}", 50_000m + tur),
                () => ayse.Izin.DuzenYazAsync(new DateOnly(2026, 1, 5 + tur), Hafta(tur % 2 == 0 ? DayKind.Off : DayKind.WeeklyRest)),
                () => ayse.Hesap.KuralYazAsync(true, $"2026-{(tur % 11) + 1:00}", null, (PayItem.DailyMeal, 100m + tur)),
            ];

            var yanitlar = await Task.WhenAll(istekler.Select(i => i()));

            yanitlar.Select(y => (int)y.StatusCode).Should().OnlyContain(d => d == 200 || d == 204 || d == 409);
            var kapandi = yanitlar[2].IsSuccessStatusCode;
            var ay = await ayse.AyAsync();
            ay.State.Should().Be(kapandi ? MonthState.Closed : tur == 0 || ay.History.Count == 0 ? MonthState.Open : MonthState.Reopened);
            if (!kapandi)
            {
                continue;
            }

            // Kapanıştan önce yazılan özeti değiştirirdi; kapandıysa hiçbiri yazılmamıştır.
            var donmus = (await ayse.Puantaj.AyAsync(2026, 11), await burak.Puantaj.AyAsync(2026, 11), await burak.Hesap.HesapAsync(2026, 11));
            await ayse.GeriAcAsync(ay.History[0].Id);
            (await ayse.AyAsync()).Fingerprint.Should().Be(gorulen, "ay, onaylanan haliyle kapandı");
            (await ayse.Puantaj.AyAsync(2026, 11), await burak.Puantaj.AyAsync(2026, 11), await burak.Hesap.HesapAsync(2026, 11))
                .Should().BeEquivalentTo(donmus, o => o.Excluding(a => a.Name == "Closing"));
        }
    }

    /// <summary>Çift kapatma tek kapanış bırakır; aynı anda geri açma da bir kez yazılır.</summary>
    [Fact]
    public async Task CiftKapatmaVeCiftAcma_TekKezYazilir()
    {
        var ayse = await HazirAsync(fikstur);
        var musavir = await ayse.MusavirAsync();
        for (var tur = 1; tur <= Tur; tur++)
        {
            var gorulen = (await ayse.AyAsync()).Fingerprint;
            var kapatmalar = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ayse.KapatDeneAsync(ozet: gorulen)));
            kapatmalar.Select(y => (int)y.StatusCode).Order().Should().Equal(204, 409, 409, 409);

            var ay = await ayse.AyAsync();
            ay.History.Should().HaveCount(tur);
            var acmalar = await Task.WhenAll(
                ayse.GeriAcDeneAsync(ay.History[0].Id, "Yetkili açtı"), musavir.GeriAcDeneAsync(ay.History[0].Id, "Müşavir açtı"));
            acmalar.Select(y => (int)y.StatusCode).Order().Should().Equal(204, 409);
            (await ayse.AyAsync()).History[0].Reopening!.Reason.Should().Be(
                acmalar[0].IsSuccessStatusCode ? "Yetkili açtı" : "Müşavir açtı");
        }
    }

    /// <summary>Açma ile yazma, açma ile yeniden kapatma: hangisi önce gelirse; hiçbiri beklenmeyen hatayla bitmez.</summary>
    [Fact]
    public async Task AcarkenGelenYazmaVeKapatma_SirayaGirer()
    {
        var ayse = await HazirAsync(fikstur);
        var yazilan = 0;
        for (var tur = 0; tur < Tur; tur++)
        {
            var gorulen = (await ayse.AyAsync()).Fingerprint;
            (await ayse.KapatDeneAsync(ozet: gorulen)).EnsureSuccessStatusCode();
            var kapanis = (await ayse.AyAsync()).History[0].Id;

            var gun = new DateOnly(2026, 11, 2).AddDays(tur);
            var yanitlar = await Task.WhenAll(
                ayse.GeriAcDeneAsync(kapanis), ayse.Puantaj.YazDeneAsync(Calisma($"{gun:yyyy-MM-dd}", 60)), ayse.KapatDeneAsync(ozet: gorulen));

            yanitlar[0].StatusCode.Should().Be(HttpStatusCode.NoContent);
            yanitlar.Skip(1).Select(y => (int)y.StatusCode).Should().OnlyContain(d => d == 200 || d == 204 || d == 409);
            yazilan += yanitlar[1].IsSuccessStatusCode ? 1 : 0;
            var ay = await ayse.AyAsync();
            ay.State.Should().Be(yanitlar[2].IsSuccessStatusCode ? MonthState.Closed : MonthState.Reopened);
            if (yanitlar[2].IsSuccessStatusCode)
            {
                yanitlar[1].IsSuccessStatusCode.Should().BeFalse("yazma araya girseydi özet değişirdi");
                await ayse.GeriAcAsync(ay.History[0].Id);
            }

            (await ayse.Puantaj.AyAsync(2026, 11)).Entries.Should().HaveCount(yazilan);
        }
    }

    /// <summary>Kabul ölçütü: yazma sürerken kapanış bekler ve yazılanı görür.</summary>
    [Fact]
    public async Task SurenYazma_KapanisiBekletir_KapanisYazilaniGorur()
    {
        var ayse = await HazirAsync(fikstur);
        var gorulen = (await ayse.AyAsync()).Fingerprint;
        var yazma = TestSunucusu.CalistirAsync(ayse.Veritabani, $"""
            BEGIN TRAN;
            EXEC sp_getapplock @Resource = N'Ekipzen.Months', @LockMode = N'Shared', @LockOwner = N'Transaction';
            UPDATE Employees SET JobTitle = JobTitle WHERE Id = {ayse.Izin.Personel};
            WHILE NOT EXISTS (SELECT 1 FROM sys.dm_exec_requests WHERE blocking_session_id = @@SPID) WAITFOR DELAY '00:00:00.050';
            UPDATE WorkPatterns SET EffectiveFrom = '2026-11-10';
            COMMIT;
            """);
        await AyKilidiBekleyeniAsync(ayse, "GRANT");

        var kapatma = await ayse.KapatDeneAsync(ozet: gorulen);
        await yazma;

        await ReddedilirAsync(Task.FromResult(kapatma), HttpStatusCode.Conflict, "closing_blocked");
        (await ayse.AyAsync()).Items[0].Issue.Should().Be(Domain.Timesheets.TimesheetIssueKind.WorkPatternMissing);
    }

    /// <summary>
    /// Kabul ölçütü: kilitlenme olmaz, çünkü ay kilidi personelin satırından önce alınır. Ters sırada süren yazma satırı, satırı
    /// tutan ikinci yazma sıradaki kapanışı, kapanış da süren yazmayı beklerdi; SQL Server birini geri alırdı.
    /// </summary>
    [Fact]
    public async Task KapanisSiradaykenGelenYazma_PersonelSatiriniTutmadanBekler()
    {
        var ayse = await HazirAsync(fikstur);
        var gorulen = (await ayse.AyAsync()).Fingerprint;
        var suren = TestSunucusu.CalistirAsync(ayse.Veritabani, $"""
            BEGIN TRAN;
            EXEC sp_getapplock @Resource = N'Ekipzen.Months', @LockMode = N'Shared', @LockOwner = N'Transaction';
            WHILE (SELECT COUNT(*) FROM sys.dm_tran_locks WHERE resource_type = 'APPLICATION' AND request_status = 'WAIT' AND resource_database_id = DB_ID()) < 2
                WAITFOR DELAY '00:00:00.050';
            UPDATE Employees SET JobTitle = JobTitle WHERE Id = {ayse.Izin.Personel};
            COMMIT;
            """);
        await AyKilidiBekleyeniAsync(ayse, "GRANT");
        var kapatma = ayse.KapatDeneAsync(ozet: gorulen);
        await AyKilidiBekleyeniAsync(ayse, "WAIT");

        await ReddedilirAsync(ayse.Puantaj.YazDeneAsync(Calisma("2026-11-10", 60)), HttpStatusCode.Conflict, "month_closed");
        (await kapatma).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await suren;
    }

    private static async Task AyKilidiBekleyeniAsync(Kapanislar firma, string durum)
    {
        using var sure = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await TestSunucusu.OkuAsync<int>(firma.Veritabani, $"""
            SELECT COUNT(*) FROM sys.dm_tran_locks
            WHERE resource_type = 'APPLICATION' AND request_status = '{durum}' AND resource_database_id = DB_ID()
            """) == 0)
        {
            await Task.Delay(20, sure.Token);
        }
    }
}
