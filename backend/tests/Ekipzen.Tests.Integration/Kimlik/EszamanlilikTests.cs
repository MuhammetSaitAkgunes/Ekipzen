using System.Data.Common;
using System.Net;
using Ekipzen.Infrastructure.Platform;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>Parola değişirken gelen öteki istekler. Sıra rastlantıya bırakılmaz, istek belli bir noktada bekletilir.</summary>
public sealed class EszamanlilikTests(KimlikFiksturu fikstur) : IClassFixture<KimlikFiksturu>
{
    private const string YeniParola = "Yepyeni-Parola-2";

    /// <summary>Öteki isteğin ilerleyebildiği yere kadar gitmesi ya da kilitte beklemeye başlaması için.</summary>
    private static readonly TimeSpan IlerlemePayi = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task ParolaDegisirken_EskiParolaylaSurenGiris_OturumAcamaz()
    {
        var eposta = await fikstur.KisiAsync();
        var oturum = await fikstur.GirisAsync(eposta);
        var durak = new Durak();
        await using var uygulama = fikstur.YeniUygulama(servisler: s =>
            s.AddSingleton<IPasswordHasher<PlatformUser>>(new BekletenHasher(durak)));

        var giris = Task.Run(() => fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, uygulama));
        await durak.VarildiAsync();
        var yeni = await KimlikFiksturu.OkuAsync(await fikstur.ParolaDegistirAsync(YeniParola, oturum.AccessToken));
        durak.Birak();

        (await giris).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AcikOturumSayisiAsync(oturum.User.Id)).Should().Be(1);
        (await fikstur.YenileAsync(yeni.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("giris")]
    [InlineData("yenileme")]
    public async Task ParolaDegisimi_SurenOturumIsleminiBekler_VeActigiOturumuKapatir(string islem)
    {
        var eposta = await fikstur.KisiAsync();
        var bu = await fikstur.GirisAsync(eposta);
        var oteki = await fikstur.GirisAsync(eposta);
        var durak = new Durak();
        await using var uygulama = fikstur.YeniUygulama(servisler: s =>
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(new YeniOturumKaydiniBekleten(durak))));

        var suren = Task.Run(() => islem == "giris"
            ? fikstur.GirisDeneAsync(eposta, KimlikFiksturu.Parola, uygulama)
            : fikstur.YenileAsync(oteki.RefreshToken, uygulama));
        await durak.VarildiAsync();
        var degisim = Task.Run(() => fikstur.ParolaDegistirAsync(YeniParola, bu.AccessToken));
        await Task.WhenAny(degisim, Task.Delay(IlerlemePayi));
        durak.Birak();

        var surenYanit = await suren;
        var degisimYaniti = await degisim;
        surenYanit.StatusCode.Should().Be(HttpStatusCode.OK);
        degisimYaniti.StatusCode.Should().Be(HttpStatusCode.OK);

        var acilan = await KimlikFiksturu.OkuAsync(surenYanit);
        (await AcikOturumSayisiAsync(bu.User.Id)).Should().Be(1);
        (await fikstur.YenileAsync(acilan.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private async Task<int> AcikOturumSayisiAsync(string kisi)
    {
        await using var baglam = fikstur.Veritabani.YeniBaglam();
        return await baglam.RefreshTokens.CountAsync(t => t.UserId == kisi && t.RevokedAtUtc == null);
    }

    /// <summary>İlk geleni bırakılana kadar bekletir, sonrakilere karışmaz.</summary>
    private sealed class Durak
    {
        private static readonly TimeSpan EnUzun = TimeSpan.FromSeconds(30);
        private readonly TaskCompletionSource _varildi = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _birakildi = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task VarildiAsync() => _varildi.Task.WaitAsync(EnUzun);

        public void Birak() => _birakildi.TrySetResult();

        public Task BekleAsync() => _varildi.TrySetResult() ? _birakildi.Task.WaitAsync(EnUzun) : Task.CompletedTask;
    }

    private sealed class BekletenHasher(Durak durak) : PasswordHasher<PlatformUser>
    {
        public override PasswordVerificationResult VerifyHashedPassword(
            PlatformUser user, string hashedPassword, string providedPassword)
        {
            var sonuc = base.VerifyHashedPassword(user, hashedPassword, providedPassword);
            durak.BekleAsync().GetAwaiter().GetResult();
            return sonuc;
        }
    }

    private sealed class YeniOturumKaydiniBekleten(Durak durak) : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO [RefreshTokens]", StringComparison.Ordinal))
            {
                await durak.BekleAsync();
            }

            return result;
        }
    }
}
