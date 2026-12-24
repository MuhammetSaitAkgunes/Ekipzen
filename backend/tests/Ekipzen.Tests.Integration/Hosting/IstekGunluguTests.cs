using System.Net;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Hosting;

/// <summary>Günlükteki durum kodu istemcinin aldığıyla aynı olmalı; yoksa gerçek arızalar görünmez.</summary>
public sealed class IstekGunluguTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    [Theory]
    [InlineData("kimse@ornek.test", HttpStatusCode.Unauthorized)]
    [InlineData("eposta-degil", HttpStatusCode.BadRequest)]
    public async Task ReddedilenIstek_KendiKoduylaVeHataSayilmadanYazilir(string eposta, HttpStatusCode kod)
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.YeniUygulama(servisler: s => s.AddSingleton<ILogEventSink>(gunluk));

        (await fikstur.GirisDeneAsync(eposta, "Yanlis-Parola-1", uygulama)).StatusCode.Should().Be(kod);

        gunluk.IstekKodu("/api/auth/login").Should().Be((int)kod);
        gunluk.Olaylar.Should().NotContain(o => o.Level >= LogEventLevel.Error || o.Exception != null);
    }

    [Fact]
    public async Task BeklenmeyenHata_500OlarakVeAyrintisiylaYazilir()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.YeniUygulama(
            ayarlar => ayarlar["ConnectionStrings:PlatformConnection"] += ";Database=OlmayanVeritabani",
            servisler => servisler.AddSingleton<ILogEventSink>(gunluk));

        var yanit = await fikstur.GirisDeneAsync("kimse@ornek.test", "Yanlis-Parola-1", uygulama);

        yanit.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await yanit.Content.ReadAsStringAsync()).Should().NotContain("OlmayanVeritabani");
        gunluk.IstekKodu("/api/auth/login").Should().Be(500);
        gunluk.Olaylar.Should().Contain(o => o.Level == LogEventLevel.Error && o.Exception != null);
    }
}
