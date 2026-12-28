using System.Data.Common;
using Ekipzen.Infrastructure;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Izin;
using Ekipzen.Tests.Integration.Kimlik;
using Ekipzen.Tests.Integration.Puantaj;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Hosting;

/// <summary>
/// Kişi sayfadan ayrılınca tarayıcı süren isteklerini bırakır. Bu, arıza diye yazılırsa gerçek arızalar aralarında kaybolur.
/// </summary>
public sealed class BirakilanIstekTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string UzunSorgu = "WAITFOR DELAY '00:00:20'; SELECT 1;";

    [Theory]
    [InlineData("icra", "[Garnishments]")]
    [InlineData("belgeler", "[EmployeeDocuments]")]
    [InlineData("ucretler", "[EmployeeWages]")]
    [InlineData("sigorta-durumu", "[EmployeePayrollStatuses]")]
    [InlineData("ucretler", "[PastEmployments]")]
    public async Task SorguSurerkenBirakilanIstek_499Yazilir_HataSayilmaz(string adres, string tablo)
    {
        var gunluk = new Gunluk();
        await using var uygulama = Uygulama(gunluk, new KomutuDegistiren(tablo, UzunSorgu));
        var kisi = await KisiAsync(uygulama);
        using var birak = new CancellationTokenSource();

        var istek = kisi.Izin.Uygulama!.CreateClient().SendAsync(Istek(kisi, adres), birak.Token);
        await SorguBaslayincaAsync(kisi);
        await birak.CancelAsync();

        await istek.Invoking(i => i).Should().ThrowAsync<OperationCanceledException>();
        (await YazilanKodAsync(gunluk, $"{kisi.PersonelAdresi}/{adres}")).Should().Be(499);
        gunluk.Olaylar.Where(o => o.Level >= LogEventLevel.Error).Select(o => o.RenderMessage() + o.Exception).Should().BeEmpty();
    }

    /// <summary>İstek bırakılmış olsa da sunucunun kendi hatası arızadır; nedeni günlükte kalır.</summary>
    [Fact]
    public async Task BirakilanIstekteGercekSqlHatasi_GizlenmezVe500Yazilir()
    {
        var gunluk = new Gunluk();
        var durak = new Durak();
        await using var uygulama = Uygulama(gunluk, new IptaldenSonraBozulan(durak, "[Garnishments]"));
        var kisi = await KisiAsync(uygulama);
        using var birak = new CancellationTokenSource();

        var istek = uygulama.CreateClient().SendAsync(Istek(kisi, "icra"), birak.Token);
        await durak.VarildiAsync();
        await birak.CancelAsync();
        durak.Birak();

        await istek.Invoking(i => i).Should().ThrowAsync<OperationCanceledException>();
        (await YazilanKodAsync(gunluk, $"{kisi.PersonelAdresi}/icra")).Should().Be(500);
        gunluk.Olaylar.Should().Contain(o => o.Level == LogEventLevel.Error && o.Exception!.ToString().Contains("Gerçek arıza"));
    }

    /// <summary>Kimse isteği bırakmamışken iptal edilen sorgu arızadır: 499 yazılsaydı günlükte görünmezdi.</summary>
    [Fact]
    public async Task BekleyenIstekteIptalEdilenSorgu_500Yazilir()
    {
        var gunluk = new Gunluk();
        await using var uygulama = Uygulama(gunluk, new KendiliktenIptalEdilen("[Garnishments]"));
        var kisi = await KisiAsync(uygulama);

        var yanit = await uygulama.CreateClient().SendAsync(Istek(kisi, "icra"));

        ((int)yanit.StatusCode).Should().Be(500);
        (await YazilanKodAsync(gunluk, $"{kisi.PersonelAdresi}/icra")).Should().Be(500);
        gunluk.Olaylar.Should().Contain(o => o.Level == LogEventLevel.Error && SqlErrors.IsCanceledCommand(o.Exception!));
    }

    private WebApplicationFactory<Program> Uygulama(Gunluk gunluk, IInterceptor araci) => fikstur.Kimlik.YeniUygulama(servisler: s =>
    {
        s.AddSingleton<ILogEventSink>(gunluk);
        s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(araci));
    });

    private async Task<Puantajlar> KisiAsync(WebApplicationFactory<Program> uygulama)
    {
        var eposta = await fikstur.Kimlik.KisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: eposta);
        var token = (await fikstur.Kimlik.IkiAdimliGirisAsync(eposta)).AccessToken;
        var kisi = await new Izinler(fikstur, firma, token, 0).PersonelEkleAsync();
        return new Puantajlar(kisi with { Uygulama = uygulama });
    }

    private static HttpRequestMessage Istek(Puantajlar kisi, string adres) => new(HttpMethod.Get, $"{kisi.PersonelAdresi}/{adres}")
    {
        Headers = { Authorization = new("Bearer", kisi.Izin.Token) },
    };

    private static Task SorguBaslayincaAsync(Puantajlar kisi) => OlunayaKadarAsync(async () => await TestSunucusu.OkuAsync<int>(
        kisi.Izin.Firma.DatabaseName,
        "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND wait_type = N'WAITFOR'") > 0);

    private static async Task<int> YazilanKodAsync(Gunluk gunluk, string yol)
    {
        await OlunayaKadarAsync(() => Task.FromResult(gunluk.Olaylar.Any(o =>
            o.Properties.ContainsKey("Elapsed") && o.Properties.TryGetValue("RequestPath", out var p) && p.ToString() == $"\"{yol}\"")));
        return gunluk.IstekKodu(yol);
    }

    private static async Task OlunayaKadarAsync(Func<Task<bool>> oldu)
    {
        using var sinir = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (!await oldu())
        {
            await Task.Delay(50, sinir.Token);
        }
    }

    /// <summary>Komutu istek bırakılana kadar bekletir, sonra iptalden bağımsız çalıştırıp sunucuya reddettirir.</summary>
    private sealed class IptaldenSonraBozulan(Durak durak, string parca) : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (!command.CommandText.Contains(parca, StringComparison.Ordinal))
            {
                return result;
            }

            await durak.BekleAsync();
            command.CommandText = "THROW 50000, N'Gerçek arıza', 1;";
            return InterceptionResult<DbDataReader>.SuppressWithResult(await command.ExecuteReaderAsync(CancellationToken.None));
        }
    }

    /// <summary>Süren komutu, istekten bağımsız olarak iptal eder.</summary>
    private sealed class KendiliktenIptalEdilen(string parca) : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (!command.CommandText.Contains(parca, StringComparison.Ordinal))
            {
                return result;
            }

            command.CommandText = UzunSorgu;
            var suren = command.ExecuteReaderAsync(CancellationToken.None);
            await Task.Delay(500, CancellationToken.None);
            command.Cancel();
            return InterceptionResult<DbDataReader>.SuppressWithResult(await suren);
        }
    }
}
