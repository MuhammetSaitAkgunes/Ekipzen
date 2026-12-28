using System.Net;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Leave;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kimlik;
using Ekipzen.Tests.Integration.Puantaj;
using FluentAssertions;
using static Ekipzen.Tests.Integration.Izin.Izinler;

namespace Ekipzen.Tests.Integration.Izin;

/// <summary>Tam aynı anda gelen nadir istekler: yanıt beklenmeyen hata değil, "yazıldı" ya da "çakıştı" olur.</summary>
public sealed class AyniAndaTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const int Tur = 25;

    [Fact]
    public async Task AyniDuzeniSilenVeDuzelten_YaYapilirYaCakisir()
    {
        var ayse = await PersonelAsync();
        var gun = new DateOnly(2026, 6, 1);
        for (var tur = 0; tur < Tur; tur++)
        {
            await ayse.DuzenYazAsync(gun, Hafta());
            HttpStatusCode[] silinenler = [.. (await Task.WhenAll(ayse.DuzenSilAsync(gun), ayse.DuzenSilAsync(gun))).Select(y => y.StatusCode)];
            silinenler.Should().OnlyContain(d => d == HttpStatusCode.NoContent || d == HttpStatusCode.Conflict);

            await ayse.DuzenYazAsync(gun, Hafta());
            var surum = (await ayse.DuzenlerAsync()).Single(d => d.EffectiveFrom == gun).Version;
            var yanitlar = await Task.WhenAll(ayse.DuzenYazAsync(gun, Hafta(DayKind.Off), surum), ayse.DuzenSilAsync(gun));
            yanitlar.Select(y => y.StatusCode).Should().OnlyContain(d =>
                d == HttpStatusCode.OK || d == HttpStatusCode.NoContent || d == HttpStatusCode.Conflict);
            await ayse.DuzenSilAsync(gun);
        }
    }

    /// <summary>Aynı gönderim numarası iki personele tam aynı anda gelirse biri yazılır, öteki çakışır.</summary>
    [Fact]
    public async Task AyniGonderimIkiPersonele_BiriYazilir_OtekiCakisir()
    {
        var ayse = await PersonelAsync();
        var burak = await ayse.PersonelEkleAsync(ad: "Burak");
        Func<Izinler, Guid, int, Task<HttpResponseMessage>>[] yazmalar =
        [
            (kisi, no, tur) => kisi.GirDeneAsync(IzinKarti(Gun(tur), Gun(tur), "unpaid"), no),
            (kisi, no, tur) => kisi.HareketDeneAsync(
                new() { Kind = LeaveMovementKind.Adjustment, Date = Tarih(Gun(tur)), Days = 1, Note = "Deneme" }, no),
            (kisi, no, tur) => new Puantajlar(kisi).YazDeneAsync(Puantajlar.Calisma(Gun(tur, sonra: 1), 60), no),
            (kisi, no, tur) => new Puantajlar(kisi).GonderAsync(
                HttpMethod.Post, $"{new Puantajlar(kisi).PersonelAdresi}/icra", new { requestId = no, garnishment = Icra(tur) }),
        ];

        foreach (var yaz in yazmalar)
        {
            for (var tur = 0; tur < Tur; tur++)
            {
                var gonderim = Guid.NewGuid();
                var yanitlar = await Task.WhenAll(yaz(ayse, gonderim, tur), yaz(burak, gonderim, tur));
                yanitlar.Select(y => (int)y.StatusCode).Order().Should().Equal(200, 409);
            }
        }
    }

    /// <summary>
    /// SQL Server birbirini bekleyen iki işlemden birini geri alır. Yazan istek 500 değil çakışma yanıtı alır, hiçbir şey
    /// yazılmamıştır ve yinelenince tamamlanır.
    /// </summary>
    [Fact]
    public async Task KilitlenmedeGeriAlinanYazma_Cakisir_YinelenenIstekYazilir()
    {
        var puantaj = new Puantajlar(await PersonelAsync());
        var (kayit, gonderim) = (Puantajlar.Calisma("2026-06-02", 60), Guid.NewGuid());
        // Okumaya izin veren, yazmayı bekleten kilit; istek beklemeye başlayınca onun tuttuğu personel satırı istenir.
        var oteki = TestSunucusu.CalistirAsync(puantaj.Izin.Firma.DatabaseName, $"""
            SET DEADLOCK_PRIORITY HIGH;
            BEGIN TRAN;
            SELECT TOP 0 Id FROM TimesheetEntries WITH (TABLOCK, HOLDLOCK);
            WHILE NOT EXISTS (SELECT 1 FROM sys.dm_exec_requests WHERE blocking_session_id = @@SPID) WAITFOR DELAY '00:00:00.050';
            UPDATE Employees SET JobTitle = JobTitle WHERE Id = {puantaj.Izin.Personel};
            ROLLBACK;
            """);
        await KilitAlindiAsync(puantaj.Izin.Firma.DatabaseName);

        var yanit = await puantaj.YazDeneAsync(kayit, gonderim);
        await oteki;

        yanit.StatusCode.Should().Be(HttpStatusCode.Conflict, await yanit.Content.ReadAsStringAsync());
        (await SorunAsync(yanit)).Code.Should().BeNull("kayıt değişmedi, istek olduğu gibi yinelenebilir");
        (await puantaj.AyAsync(2026, 6)).Entries.Should().BeEmpty();
        await puantaj.YazAsync(kayit, gonderim);
        (await puantaj.AyAsync(2026, 6)).Entries.Should().ContainSingle();
    }

    private static async Task KilitAlindiAsync(string veritabani)
    {
        while (await TestSunucusu.OkuAsync<int>(veritabani, """
            SELECT COUNT(*) FROM sys.dm_tran_locks
            WHERE resource_type = 'OBJECT' AND request_mode = 'S' AND resource_associated_entity_id = OBJECT_ID('TimesheetEntries')
              AND resource_database_id = DB_ID()
            """) == 0)
        {
            await Task.Delay(20);
        }
    }

    private static string Gun(int tur, int sonra = 0) => $"{new DateOnly(2026, 6, 1).AddDays((tur * 7) + sonra):yyyy-MM-dd}";

    private static GarnishmentCard Icra(int tur) => new()
    {
        Office = "Deneme 3. İcra Dairesi", FileNumber = $"2026/{90_000 + tur} Esas", ServedOn = Tarih("2026-10-05"),
        DeductionType = DeductionType.Enforcement, DebtAmount = 1_000m, Rate = "1/4", Status = GarnishmentStatus.Open,
    };

    private async Task<Izinler> PersonelAsync()
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var token = (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
        return await new Izinler(fikstur, await fikstur.KuruluFirmaAsync(eposta: eposta), token, 0).PersonelEkleAsync();
    }
}
