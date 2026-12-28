using System.Net;
using Ekipzen.Application.Features.Access;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Calisan;

/// <summary>Firmanın personeline giriş açması, kapatması ve girişin kendiliğinden kapanması.</summary>
public sealed class CalisanGirisiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private static readonly DateOnly Bugun = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    /// <summary>Kabul ölçütü: firma davet eder, kişi parolasını belirleyip kendi kaydına girer.</summary>
    [Fact]
    public async Task DavetEdilenPersonel_KendiKaydinaGirer()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur, "Uydurma A.Ş.");
        var personel = await yetkili.PersonelEkleAsync();
        (await yetkili.GirisAsync(personel)).Should().Be(new EmployeeLoginDto(EmployeeLoginState.None));

        var calisan = await yetkili.CalisanAsync(personel);

        (await calisan.OkuAsync<Application.Features.Self.MyProfileDto>("ben"))
            .Should().Be(new Application.Features.Self.MyProfileDto("Uydurma A.Ş.", "Ayşe", "Yılmaz", null, new DateOnly(2025, 1, 6)));
        var giris = await yetkili.GirisAsync(personel);
        (giris.State, giris.Email).Should().Be((EmployeeLoginState.Open, calisan.Eposta));
        giris.OpenedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5));
        var kayit = (await fikstur.ErisimlerAsync(yetkili.Firma.Id)).Single(e => e.EmployeeId == personel);
        kayit.GrantedByUserId.Should().NotBeNull().And.NotBe(kayit.UserId);
    }

    /// <summary>Kabul ölçütü: erişim kapatılınca açık oturumun sonraki isteği reddedilir.</summary>
    [Fact]
    public async Task GirisKapatilinca_AyniOturumunSonrakiIstegiReddedilir_YenidenAcilabilir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);

        (await yetkili.GirisiKapatAsync(calisan.Personel)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await yetkili.GirisiKapatAsync(calisan.Personel)).StatusCode.Should().Be(HttpStatusCode.OK, "ikinci kapatma da sorunsuzdur");

        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yetkili.GirisAsync(calisan.Personel)).State.Should().Be(EmployeeLoginState.None);
        (await fikstur.ErisimlerAsync(yetkili.Firma.Id)).Single(e => e.EmployeeId == calisan.Personel)
            .RevokedByUserId.Should().NotBeNull("kapatan kayıtta kalır");

        await yetkili.CalisanAsync(calisan.Personel, calisan.Eposta, calisan.Token);
        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Ayrılış kaydı girişi kendisi kapatır; son iş günü hâlâ açıktır, yanlış yazılmış tarih düzelince geri gelir.</summary>
    [Fact]
    public async Task AyrilaninGirisi_SonGunundenSonraKendiligindenKapanir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();

        await yetkili.CikisYazAsync(calisan.Personel, Bugun);
        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK, "son iş günü bitmedi");

        await yetkili.CikisYazAsync(calisan.Personel, Bugun.AddDays(-1), yanlisti: true);
        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yetkili.GirisAsync(calisan.Personel)).State.Should().Be(EmployeeLoginState.Ended);
        (await yetkili.DavetAsync(calisan.Personel, calisan.Eposta)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        await yetkili.CikisYazAsync(calisan.Personel, null, yanlisti: true);
        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK, "hiç ayrılmamış, tarih yanlış yazılmıştı");
    }

    /// <summary>Yeniden işe alınanın eski girişi kendiliğinden açılmaz: aradan geçen sürede adres başkasına geçmiş olabilir.</summary>
    [Fact]
    public async Task YenidenIseAlinan_AncakYeniDavetleGirer()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        await yetkili.CikisYazAsync(calisan.Personel, Bugun.AddDays(-10));
        await yetkili.YenidenIseAlAsync(calisan.Personel, Bugun.AddDays(-1));

        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await yetkili.GirisAsync(calisan.Personel)).State.Should().Be(EmployeeLoginState.Ended);

        await yetkili.CalisanAsync(calisan.Personel, calisan.Eposta, calisan.Token);
        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
        (await fikstur.ErisimlerAsync(yetkili.Firma.Id)).Where(e => e.EmployeeId == calisan.Personel)
            .Should().HaveCount(2).And.ContainSingle(e => e.RevokedAtUtc == null);
    }

    /// <summary>Müşavir görür ama açıp kapatamaz: firmanın onayı üçüncü bir kişiye kapı açmayı içermez.</summary>
    [Fact]
    public async Task Musavir_GirisiGorur_AcipKapatamaz()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        var musavir = await yetkili.MusavirAsync();

        (await musavir.GirisAsync(calisan.Personel)).State.Should().Be(EmployeeLoginState.Open);
        HttpResponseMessage[] denemeler =
        [
            await musavir.DavetAsync(calisan.Personel, calisan.Eposta),
            await musavir.GirisiKapatAsync(calisan.Personel),
        ];

        denemeler.Select(d => d.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.Forbidden);
        (await Kisi.SorunAsync(denemeler[0])).Code.Should().Be("company_admin_required");
        (await calisan.KapiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>
    /// Hesabı olan da olmayan da aynı yanıtı ve bir e-posta alır: firma, adresin Ekipzen'de kayıtlı olup olmadığını
    /// öğrenemez. Hesabı olana giden iletide firma adı ve parola bağlantısı yoktur.
    /// </summary>
    [Fact]
    public async Task DavetYaniti_HesabinVarOldugunuSoylemez()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur, "Uydurma A.Ş.");
        var (hesapli, hesapsiz) = (await fikstur.Kimlik.KisiAsync(), KimlikFiksturu.YeniEposta());
        var onceki = fikstur.Kimlik.Epostalar(hesapli).Count;

        var birinci = await yetkili.DavetAsync(await yetkili.PersonelEkleAsync("Ayşe"), hesapli);
        var ikinci = await yetkili.DavetAsync(await yetkili.PersonelEkleAsync("Can"), hesapsiz);

        var a = await Kisi.OkuAsync<EmployeeLoginDto>(birinci);
        var b = await Kisi.OkuAsync<EmployeeLoginDto>(ikinci);
        (a with { Email = null, OpenedAtUtc = null }).Should().Be(b with { Email = null, OpenedAtUtc = null });
        var haber = fikstur.Kimlik.Epostalar(hesapli).Skip(onceki).Should().ContainSingle().Which;
        haber.Body.Should().NotContain("Uydurma").And.NotContain("token").And.Contain("https://ekipzen.test/app");
        fikstur.Kimlik.DavetTokeni(hesapsiz).Should().NotBeEmpty();
    }

    /// <summary>Kaybolan davet için aynı düğmeye yeniden basılır; ikinci giriş açılmaz.</summary>
    [Fact]
    public async Task AyniDavetYinelenince_EpostaYenidenGider_IkinciGirisAcilmaz()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var personel = await yetkili.PersonelEkleAsync();
        var eposta = KimlikFiksturu.YeniEposta();

        (await yetkili.DavetAsync(personel, eposta)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await yetkili.DavetAsync(personel, eposta.ToUpperInvariant())).StatusCode.Should().Be(HttpStatusCode.OK);

        fikstur.Kimlik.Epostalar(eposta).Should().HaveCount(2);
        (await fikstur.ErisimlerAsync(yetkili.Firma.Id)).Should().ContainSingle(e => e.EmployeeId == personel);
    }

    [Fact]
    public async Task IkinciAdresVeBaskasininAdresi_Reddedilir()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var calisan = await yetkili.CalisanAsync();
        var oteki = await yetkili.PersonelEkleAsync("Can");
        var yeniAdres = KimlikFiksturu.YeniEposta();

        (await yetkili.DavetAsync(calisan.Personel, yeniAdres)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await yetkili.DavetAsync(oteki, calisan.Eposta)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        fikstur.Kimlik.Epostalar(yeniAdres).Should().BeEmpty("reddedilen davet kimseye gitmez");
        (await yetkili.GirisAsync(oteki)).State.Should().Be(EmployeeLoginState.None);
    }

    /// <summary>İki sekmeden aynı anda davet: biri açar, öteki çakışma alır; iki açık giriş oluşmaz.</summary>
    [Fact]
    public async Task AyniAndaIkiDavet_TekGirisAcar()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var personel = await yetkili.PersonelEkleAsync();
        var kisiler = new[] { await fikstur.Kimlik.KisiAsync(), await fikstur.Kimlik.KisiAsync() };

        var yanitlar = await Task.WhenAll(kisiler.Select(k => yetkili.DavetAsync(personel, k)));

        yanitlar.Select(y => y.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await fikstur.ErisimlerAsync(yetkili.Firma.Id)).Should().ContainSingle(e => e.EmployeeId == personel);
    }

    /// <summary>Hesabı olmayan adrese iki istek birlikte gelirse ikincisi çakışma alır; adres günlüğe düşmez.</summary>
    [Theory]
    [InlineData("INSERT INTO [AspNetUsers]")]
    [InlineData("[NormalizedUserName] = @")]
    public async Task HesabiOlmayanAdreseAyniAndaIkiDavet_IkincisiCakismaAlir(string bekleyenKomut)
    {
        var gunluk = new Gunluk();
        var durak = new Durak();
        await using var yavas = fikstur.Kimlik.YeniUygulama(servisler: s =>
        {
            s.AddSingleton<ILogEventSink>(gunluk);
            s.ConfigureDbContext<PlatformDbContext>(o => o.AddInterceptors(new KomutuBekleten(durak, bekleyenKomut)));
        });
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var personel = await yetkili.PersonelEkleAsync();
        var eposta = KimlikFiksturu.YeniEposta();

        var geciken = Task.Run(() => (yetkili with { Uygulama = yavas }).DavetAsync(personel, eposta));
        await durak.VarildiAsync();
        (await yetkili.DavetAsync(personel, eposta)).StatusCode.Should().Be(HttpStatusCode.OK);
        durak.Birak();

        var yanit = await geciken;
        yanit.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Kisi.SorunAsync(yanit)).Title.Should().Be("Bu adrese aynı anda başka bir istekle hesap açıldı. Yeniden deneyin.");
        (await fikstur.ErisimlerAsync(yetkili.Firma.Id)).Should().ContainSingle(e => e.EmployeeId == personel);
        gunluk.Olaylar.Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception)
            .Where(y => y.Contains(eposta, StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();
    }

    /// <summary>Firma, girdiği adresin hesapta nasıl yazıldığını görmez; hep aynı biçimi okur.</summary>
    [Fact]
    public async Task DonenAdres_HesaptakiYazilisiSoylemez()
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var kisi = Guid.NewGuid().ToString("N");
        await fikstur.Kimlik.DavetEtAsync($"Selin.{kisi}@Ornek.test");
        var (kayitli, yeni) = (await yetkili.PersonelEkleAsync("Selin"), await yetkili.PersonelEkleAsync("Can"));

        var yanitlar = new[]
        {
            await Kisi.OkuAsync<EmployeeLoginDto>(await yetkili.DavetAsync(kayitli, $"SELIN.{kisi}@ornek.TEST")),
            await yetkili.GirisAsync(kayitli),
            await Kisi.OkuAsync<EmployeeLoginDto>(await yetkili.DavetAsync(yeni, $"CIN.{kisi}@ornek.TEST")),
            await yetkili.GirisAsync(yeni),
        };

        yanitlar.Select(y => y.Email).Should().Equal(
            $"selin.{kisi}@ornek.test", $"selin.{kisi}@ornek.test", $"cin.{kisi}@ornek.test", $"cin.{kisi}@ornek.test");
        var baska = await yetkili.DavetAsync(kayitli, KimlikFiksturu.YeniEposta());
        (await Kisi.SorunAsync(baska)).Title.Should().Contain($"selin.{kisi}@ornek.test");
    }

    [Fact]
    public async Task EpostaGitmezse_GirisAcilmaz()
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s =>
            s.AddScoped<Application.Common.Email.IEmailSender, BozukEposta>());
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur) with { Uygulama = uygulama };
        var personel = await yetkili.PersonelEkleAsync();

        (await yetkili.DavetAsync(personel, KimlikFiksturu.YeniEposta())).IsSuccessStatusCode.Should().BeFalse();

        (await yetkili.GirisAsync(personel)).State.Should().Be(EmployeeLoginState.None);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("adres-degil")]
    public async Task GecersizAdres_Reddedilir(string? eposta)
    {
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);

        (await yetkili.DavetAsync(await yetkili.PersonelEkleAsync(), eposta!)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await yetkili.DavetAsync(9999, KimlikFiksturu.YeniEposta())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Adres ve kişinin adı en ayrıntılı günlükte de yazmaz; açan, kapatan ve numaralar yazar.</summary>
    [Fact]
    public async Task Gunlukte_AdresVeAdYazmaz()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var yetkili = await FirmaTarafi.YetkiliAsync(fikstur);
        var personel = await yetkili.PersonelEkleAsync("Uydurmacan");
        var eposta = KimlikFiksturu.YeniEposta();
        yetkili = yetkili with { Uygulama = uygulama };

        (await yetkili.DavetAsync(personel, eposta)).EnsureSuccessStatusCode();
        await yetkili.GirisAsync(personel);
        (await yetkili.GirisiKapatAsync(personel)).EnsureSuccessStatusCode();

        var yazilanlar = gunluk.Olaylar
            .Select(o => o.RenderMessage() + string.Join(' ', o.Properties.Values) + o.Exception).ToList();
        yazilanlar.Should().Contain(y => y.Contains("Çalışan girişi açıldı")).And.Contain(y => y.Contains("Çalışan girişi kapatıldı"));
        yazilanlar.Where(y => y.Contains(eposta) || y.Contains("Uydurmacan")).Should().BeEmpty();
    }

    private sealed class BozukEposta : Application.Common.Email.IEmailSender
    {
        public Task SendAsync(Application.Common.Email.EmailMessage message, CancellationToken cancellationToken) =>
            throw new IOException("Uydurma arıza.");
    }
}
