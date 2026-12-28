using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace Ekipzen.Tests.Integration.Personel;

/// <summary>Ayrılıp yeniden işe alınan personelin çalışma dönemleri.</summary>
public sealed partial class PersonelTests
{
    private static readonly DateOnly IlkAyrilis = new(2026, 3, 31);

    private static EmployeeCard Ayrilan => Ayse with { TerminationDate = IlkAyrilis, TerminationReason = "03" };

    private static EmployeeCard IkinciDonem => Ayse with
    {
        Phone = "0555 000 00 09",
        HireDate = new DateOnly(2026, 6, 1),
        JobTitle = "Depo sorumlusu",
        Department = "Depo",
        OccupationCode = "4321.01",
        ContractType = ContractType.FixedTerm,
        WorkType = WorkType.PartTime,
    };

    /// <summary>Kabul ölçütü: biten dönem tarihleri ve iş bilgileriyle kartta kalır, bu birden çok kez olabilir.</summary>
    [Fact]
    public async Task YenidenIseAlinan_OncekiDonemleriKarttaKalir_ListedeTekVeCalisiyor()
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        ayrilan.PastEmployments.Should().BeEmpty();

        var donen = await KartAsync(await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem));

        donen.Id.Should().Be(ayrilan.Id, "bir TC firmada tek karttır");
        donen.Employee.Should().Be(IkinciDonem);
        var ilk = donen.PastEmployments.Should().ContainSingle().Subject;
        ilk.Should().Be(new PastEmploymentDto(
            ilk.Id, Ayse.HireDate!.Value, IlkAyrilis, "03", Ayse.JobTitle, Ayse.Department, Ayse.OccupationCode, Ayse.ContractType, Ayse.WorkType));
        (await ofis.AraAsync(null, EmploymentStatus.Active)).Items.Should().ContainSingle().Which.Should().Be(new EmployeeListItemDto(
            donen.Id, "Ayşe", "Yılmaz", "Depo sorumlusu", "Depo", IkinciDonem.HireDate!.Value, null, true));
        (await ofis.AraAsync(null, EmploymentStatus.Left)).Total.Should().Be(0);
        (await ofis.AraAsync(Tc)).Total.Should().Be(1);

        (await (await ofis.GetirAsync(donen.Id)).Content.ReadAsStringAsync()).Should().Contain(
            $$"""
            "pastEmployments":[{"id":{{ilk.Id}},"hireDate":"2026-01-05","terminationDate":"2026-03-31","terminationReason":"03","jobTitle":"Muhasebe elemanı","department":"Muhasebe","occupationCode":"3313.03","contractType":"Indefinite","workType":"FullTime"}]
            """, "ekran bu biçimi okur");

        var ikinciAyrilis = new DateOnly(2026, 9, 30);
        var yineAyrilan = await KartAsync(await ofis.DuzeltAsync(donen, IkinciDonem with { TerminationDate = ikinciAyrilis }));
        yineAyrilan.PastEmployments.Should().Equal([ilk], "ayrılış yazmak dönem açmaz");
        var ucuncu = await KartAsync(await ofis.YenidenIseAlAsync(yineAyrilan, Ayse with { HireDate = ikinciAyrilis.AddDays(1) }));

        ucuncu.PastEmployments.Select(d => (d.HireDate, d.TerminationDate, d.JobTitle)).Should().Equal(
            [(IkinciDonem.HireDate!.Value, ikinciAyrilis, "Depo sorumlusu"), (Ayse.HireDate!.Value, IlkAyrilis, "Muhasebe elemanı")],
            "en yeni dönem önce gelir");
        (await ofis.OkuAsync(ayrilan.Id)).Should().BeEquivalentTo(ucuncu, o => o.WithStrictOrdering());
    }

    /// <summary>
    /// Ayrılış nedeni hastalığı ele verebilir: kartta da biten dönemde de şifreli durur, bütün düzeyler açık günlüğe ve
    /// hata yanıtlarına düşmez. Tarihsiz neden veritabanına başka yoldan da yazılamaz.
    /// </summary>
    [Fact]
    public async Task AyrilisNedeni_SifreliDurur_GunlugeDusmez_TarihsizYazilamaz()
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var ofis = (await OfisAsync()) with { Uygulama = uygulama };
        const string saglik = "İşveren tarafından sağlık";
        var ayrilan = await ofis.EkleAsync(Ayrilan with { TerminationReason = "28" });
        ayrilan.Employee.TerminationReason.Should().Be("28");
        (await SifreliMiAsync("Employees")).Should().BeTrue();
        var cakisan = await ofis.DuzeltAsync(ayrilan with { Version = [1] }, Ayrilan with { TerminationReason = "24" });
        cakisan.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var donen = await KartAsync(await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem));

        donen.PastEmployments.Should().ContainSingle().Which.TerminationReason.Should().Be("28");
        (await SifreliMiAsync("PastEmployments")).Should().BeTrue();
        Yazilanlar(gunluk)
            .Append(await cakisan.Content.ReadAsStringAsync())
            .Where(y => y.Contains(saglik) || y.Contains("\"28\"") || y.Contains("'28'") || y.Contains("\"24\"")).Should().BeEmpty();
        var tarihsiz = () => TestSunucusu.CalistirAsync(ofis.Firma.DatabaseName, "UPDATE Employees SET TerminationReasonProtected = N'x'");
        (await tarihsiz.Should().ThrowAsync<Exception>()).WithMessage("*CK_Employees_TerminationReason*");

        async Task<bool> SifreliMiAsync(string tablo) => await TestSunucusu.OkuAsync<int>(
            ofis.Firma.DatabaseName, $"SELECT COUNT(*) FROM {tablo} WHERE LEN(TerminationReasonProtected) > 100") == 1;
    }

    /// <summary>
    /// Kabul ölçütü: SGK'nın sonradan değiştirdiği ya da boş kalmış neden biten dönemde düzeltilir; dönemin gerisi, süren
    /// dönem ve öteki dönemler değişmez, neden günlüğe düşmez.
    /// </summary>
    [Theory]
    [InlineData(AccessRole.CompanyAdmin)]
    [InlineData(AccessRole.Advisor)]
    public async Task BitenDonemin_YalnizNedeniDuzeltilir(AccessRole rol)
    {
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(
            ayarlar =>
            {
                ayarlar["Serilog:MinimumLevel:Default"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
                ayarlar["Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command"] = "Verbose";
            },
            s => s.AddSingleton<ILogEventSink>(gunluk));
        var (eposta, token) = await GirisYapmisKisiAsync();
        var firma = await fikstur.KuruluFirmaAsync(eposta: rol == AccessRole.CompanyAdmin ? eposta : null);
        if (rol == AccessRole.Advisor)
        {
            await fikstur.MusavirYapAsync(firma.Id, eposta);
        }

        var ofis = new Ofis(fikstur, firma, token) { Uygulama = uygulama };
        var donen = await KartAsync(await ofis.YenidenIseAlAsync(await ofis.EkleAsync(Ayrilan with { TerminationReason = null }), IkinciDonem));
        donen = await KartAsync(await ofis.DuzeltAsync(donen, IkinciDonem with { TerminationDate = new DateOnly(2026, 9, 30) }));
        donen = await KartAsync(await ofis.YenidenIseAlAsync(donen, IkinciDonem with { HireDate = new DateOnly(2026, 11, 2) }));
        var ilk = donen.PastEmployments[1];
        ilk.TerminationReason.Should().BeNull();

        var yazilan = await KartAsync(await ofis.NedeniDuzeltAsync(donen, ilk.Id, "28"));
        yazilan.PastEmployments.Should().Equal(donen.PastEmployments[0], ilk with { TerminationReason = "28" });
        yazilan.Employee.Should().Be(donen.Employee);
        (await ofis.OkuAsync(donen.Id)).Should().BeEquivalentTo(yazilan);

        (await KartAsync(await ofis.NedeniDuzeltAsync(donen, ilk.Id, "28"))).Version.Should().Equal(yazilan.Version, "yanıtı ulaşmayan istek yinelenir");
        var cakisan = await ofis.NedeniDuzeltAsync(donen, ilk.Id, "24");
        (await SorunAsync(cakisan)).Code.Should().Be("record_changed");
        var gecersiz = await ofis.NedeniDuzeltAsync(yazilan, ilk.Id, "06");
        await KartHatasiAsync(gecersiz, "TerminationReason");
        (await ofis.NedeniDuzeltAsync(yazilan, 9999, "03")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await KartAsync(await ofis.NedeniDuzeltAsync(yazilan, ilk.Id, null))).PastEmployments.Should().Equal(donen.PastEmployments);
        Yazilanlar(gunluk)
            .Where(y => y.Contains("\"28\"") || y.Contains("'28'") || y.Contains("TerminationReason = ") || y.Contains("\"24\"")).Should().BeEmpty();
    }

    [Fact]
    public async Task BitenDoneminNedeni_OtekiFirmadanVeBaskaKisidenDuzeltilemez()
    {
        var (a, b) = await IkiFirmaliOfisAsync();
        var kayit = await KartAsync(await a.YenidenIseAlAsync(await a.EkleAsync(Ayrilan), IkinciDonem));
        var komsu = await a.EkleAsync(Ayse with { NationalId = BaskaTc });
        var donem = kayit.PastEmployments[0].Id;

        (await b.NedeniDuzeltAsync(kayit, donem, "04")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await a.NedeniDuzeltAsync(komsu, donem, "04")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await a.OkuAsync(kayit.Id)).Should().BeEquivalentTo(kayit);
    }

    /// <summary>Aynı kartı gören iki kişi: biri nedeni, öteki nedeni ya da kartı düzeltir. Hiçbiri ötekinin yazdığını ezmez.</summary>
    [Fact]
    public async Task AyniAndaNedenVeKartDuzeltmesi_YalnizBiriYazilir()
    {
        var ofis = await OfisAsync();
        var kart = await KartAsync(await ofis.YenidenIseAlAsync(await ofis.EkleAsync(Ayrilan), IkinciDonem));
        for (var tur = 0; tur < 15; tur++)
        {
            var donem = kart.PastEmployments[0];
            // Zaten yazılı olan nedeni isteyen, sürüm eskimiş olsa da 200 alır.
            var (yeni, oteki) = donem.TerminationReason is "04" or "17" ? ("05", "15") : ("04", "17");
            var gorev = $"Görev {tur}";
            var yanitlar = await Task.WhenAll(
                ofis.NedeniDuzeltAsync(kart, donem.Id, yeni), ofis.NedeniDuzeltAsync(kart, donem.Id, oteki),
                ofis.DuzeltAsync(kart, kart.Employee with { JobTitle = gorev }));

            yanitlar.Select(y => (int)y.StatusCode).Should().BeEquivalentTo([200, 409, 409]);
            var son = await ofis.OkuAsync(kart.Id);
            (son.PastEmployments[0].TerminationReason, son.Employee.JobTitle).Should().BeOneOf(
                (yeni, kart.Employee.JobTitle), (oteki, kart.Employee.JobTitle), (donem.TerminationReason, gorev));
            kart = son;
        }
    }

    [Fact]
    public async Task YenidenIseAlma_OtekiFirmadanYapilamaz_DonemOradaGorunmez()
    {
        var (a, b) = await IkiFirmaliOfisAsync();
        var kayit = await a.EkleAsync(Ayrilan);

        (await b.YenidenIseAlAsync(kayit, IkinciDonem)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await a.OkuAsync(kayit.Id)).Should().BeEquivalentTo(kayit);

        var gonderim = Guid.NewGuid();
        var digeri = await b.EkleAsync(Ayrilan);
        digeri.Id.Should().Be(kayit.Id, "denemenin anlamı iki firmada aynı numaranın bulunmasına bağlı");
        await KartAsync(await a.YenidenIseAlAsync(kayit, IkinciDonem, gonderim));
        (await b.OkuAsync(digeri.Id)).PastEmployments.Should().BeEmpty();
        await KartAsync(await b.YenidenIseAlAsync(digeri, IkinciDonem, gonderim));
        (await SayAsync(a, "PastEmployments")).Should().Be(1);
    }

    [Fact]
    public async Task CalisanPersonel_YenidenIseAlinamaz()
    {
        var ofis = await OfisAsync();
        var calisan = await ofis.EkleAsync(Ayse);

        var sorun = await SorunAsync(await ofis.YenidenIseAlAsync(calisan, IkinciDonem));

        (sorun.Status, sorun.Title).Should().Be((409, "Bu personel zaten çalışıyor, yeniden işe alınamaz."));
        (await ofis.OkuAsync(calisan.Id)).Should().BeEquivalentTo(calisan);
    }

    /// <summary>Dönemler kesişemez: ne yeniden işe alırken ne sonradan tarih düzeltirken.</summary>
    [Fact]
    public async Task YeniDonem_OncekininSonGunundenSonraBaslar()
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        foreach (var erken in new[] { IlkAyrilis, Ayse.HireDate!.Value, new DateOnly(2025, 1, 1) })
        {
            await TarihHatasiAsync(await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem with { HireDate = erken }));
        }

        await KartHatasiAsync(
            await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem with { TerminationDate = new DateOnly(2026, 5, 1) }), "Employee.TerminationDate");
        (await ofis.OkuAsync(ayrilan.Id)).Should().BeEquivalentTo(ayrilan, "reddedilen istek iz bırakmaz");

        var ertesiGun = IkinciDonem with { HireDate = IlkAyrilis.AddDays(1) };
        var donen = await KartAsync(await ofis.YenidenIseAlAsync(ayrilan, ertesiGun));
        await TarihHatasiAsync(await ofis.DuzeltAsync(donen, ertesiGun with { HireDate = IlkAyrilis }));
        await TarihHatasiAsync(await ofis.DuzeltAsync(donen, ertesiGun with { HireDate = IlkAyrilis }, tarihYanlisti: true));
        var duzelen = await KartAsync(await ofis.DuzeltAsync(donen, IkinciDonem));
        duzelen.PastEmployments.Should().Equal(donen.PastEmployments);

        static async Task TarihHatasiAsync(HttpResponseMessage yanit) =>
            (await KartHatasiAsync(yanit, "Employee.HireDate")).Should().Be(
                "İşe giriş, önceki dönemin son çalışma gününden (31.03.2026) sonra olmalı.");
    }

    /// <summary>Kabul ölçütü: düzeltme formu biten dönemi sessizce silemez; kişi yanlış yazıldığını söylerse düzeltir.</summary>
    [Fact]
    public async Task Duzeltme_BitenDonemiOnaysizSilmez_OlaganDuzeltmedeSormaz()
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        var geriDonusGibi = Ayse with { HireDate = new DateOnly(2026, 6, 1) };

        var yineAyrilmisGibi = Ayrilan with { TerminationDate = new DateOnly(2026, 11, 30) };

        foreach (var silen in new[] { Ayse, geriDonusGibi, yineAyrilmisGibi })
        {
            var sorun = await SorunAsync(await ofis.DuzeltAsync(ayrilan, silen));
            (sorun.Status, sorun.Code).Should().Be((409, "erases_finished_employment"));
        }

        (await ofis.OkuAsync(ayrilan.Id)).Should().BeEquivalentTo(ayrilan);

        var kayanTarih = Ayrilan with { HireDate = new DateOnly(2025, 1, 5), TerminationDate = new DateOnly(2026, 4, 30), JobTitle = "Uzman" };
        var duzelen = await KartAsync(await ofis.DuzeltAsync(ayrilan, kayanTarih));
        var ayrilmamis = kayanTarih with { TerminationDate = null, TerminationReason = null };
        await KartHatasiAsync(await ofis.DuzeltAsync(duzelen, ayrilmamis with { TerminationReason = "03" }, tarihYanlisti: true),
            "Employee.TerminationReason");
        var hicAyrilmamis = await KartAsync(await ofis.DuzeltAsync(duzelen, ayrilmamis, tarihYanlisti: true));
        hicAyrilmamis.Employee.TerminationDate.Should().BeNull();
        hicAyrilmamis.PastEmployments.Should().BeEmpty("hiç ayrılmamış kişinin önceki dönemi yoktur");
    }

    /// <summary>Kayıt yazıldı ama yanıt ulaşmadı; kişi aynı formu yeniden gönderdi.</summary>
    [Fact]
    public async Task YanitiUlasmayanYenidenIseAlma_Yinelenince_IkinciDonemAcmaz()
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        await using var kopan = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KaydettiktenSonraKoparan())));
        var gonderim = Guid.NewGuid();

        (await (ofis with { Uygulama = kopan }).YenidenIseAlAsync(ayrilan, IkinciDonem, gonderim))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await SayAsync(ofis, "PastEmployments")).Should().Be(1, "denemenin anlamı kaydın yazılmış olmasına bağlı");
        var tekrar = await KartAsync(await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem, gonderim));

        tekrar.Employee.Should().Be(IkinciDonem);
        tekrar.PastEmployments.Should().ContainSingle();
    }

    /// <summary>Dönemin saklanması ile kartın değişmesi tek işlemdir; biri ötekisiz kalırsa dönem kaybolur ya da çoğalır.</summary>
    [Theory]
    [InlineData("UPDATE [Employees]")]
    [InlineData("INSERT INTO [PastEmployments]")]
    public async Task YarimdaKesilenYenidenIseAlma_IzBirakmaz(string kesilen)
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        await using var kopan = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new YazdiktanSonraKoparan(kesilen))));
        var gonderim = Guid.NewGuid();

        (await (ofis with { Uygulama = kopan }).YenidenIseAlAsync(ayrilan, IkinciDonem, gonderim))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        (await ofis.OkuAsync(ayrilan.Id)).Should().BeEquivalentTo(ayrilan);
        (await KartAsync(await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem, gonderim))).PastEmployments.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AyniAndaYenidenIseAlma_TekDonemAcar(bool ayniGonderim)
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        var gonderim = Guid.NewGuid();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
            ofis.YenidenIseAlAsync(ayrilan, IkinciDonem, ayniGonderim ? gonderim : null)));

        var basarili = ayniGonderim ? 12 : 1;
        yanitlar.Select(y => y.StatusCode).Order().Should().Equal(
            [.. Enumerable.Repeat(HttpStatusCode.OK, basarili), .. Enumerable.Repeat(HttpStatusCode.Conflict, 12 - basarili)]);
        (await SayAsync(ofis, "PastEmployments")).Should().Be(1);
    }

    /// <summary>İki istek de kartı okudu, yazarken karşılaştı.</summary>
    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.Conflict)]
    public async Task ArayaGirenYenidenIseAlma_IkinciDonemAcmaz(bool ayniGonderim, HttpStatusCode beklenen)
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        var gonderim = Guid.NewGuid();
        var durak = new Durak();
        await using var yavas = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, "INSERT INTO [PastEmployments]"))));

        var bekleyen = Task.Run(() => (ofis with { Uygulama = yavas }).YenidenIseAlAsync(ayrilan, IkinciDonem, gonderim));
        await durak.VarildiAsync();
        await KartAsync(await ofis.YenidenIseAlAsync(ayrilan, IkinciDonem, ayniGonderim ? gonderim : null));
        durak.Birak();

        (await bekleyen).StatusCode.Should().Be(beklenen);
        (await SayAsync(ofis, "PastEmployments")).Should().Be(1);
    }

    /// <summary>Bir kişi eski dönemi düzeltirken öteki yeniden işe alıyor: geciken, öncekini ezmez.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DuzeltmeIleYenidenIseAlma_BirbiriniEzmez(bool duzeltmeGecikir)
    {
        var ofis = await OfisAsync();
        var ayrilan = await ofis.EkleAsync(Ayrilan);
        var durak = new Durak();
        await using var yavas = fikstur.Kimlik.YeniUygulama(servisler: s => s.ConfigureDbContext<TenantDbContext>(o =>
            o.AddInterceptors(new KomutuBekleten(durak, "UPDATE [Employees]"))));
        Func<Ofis, Task<HttpResponseMessage>> duzelt = o => o.DuzeltAsync(ayrilan, Ayrilan with { JobTitle = "Uzman" });
        Func<Ofis, Task<HttpResponseMessage>> al = o => o.YenidenIseAlAsync(ayrilan, IkinciDonem);
        var (geciken, onceki) = duzeltmeGecikir ? (duzelt, al) : (al, duzelt);

        var bekleyen = Task.Run(() => geciken(ofis with { Uygulama = yavas }));
        await durak.VarildiAsync();
        var kalan = await KartAsync(await onceki(ofis));
        durak.Birak();

        (await SorunAsync(await bekleyen)).Code.Should().Be("record_changed");
        (await ofis.OkuAsync(ayrilan.Id)).Should().BeEquivalentTo(kalan);
        kalan.PastEmployments.Should().HaveCount(duzeltmeGecikir ? 1 : 0);
    }

    [Fact]
    public async Task YenidenIseAlma_EskiSurumle_BaskaIcerikle_YaDaBaskaPersonele_Reddedilir()
    {
        var ofis = await OfisAsync();
        var acilan = await ofis.EkleAsync(Ayrilan);
        var digeri = await ofis.EkleAsync(Ayrilan with { FirstName = "Mehmet", NationalId = BaskaTc });
        var guncel = await KartAsync(await ofis.DuzeltAsync(acilan, Ayrilan with { JobTitle = "Uzman" }));
        (await SorunAsync(await ofis.YenidenIseAlAsync(acilan, IkinciDonem))).Code.Should().Be("record_changed");
        (await SorunAsync(await ofis.YenidenIseAlAsync(guncel, IkinciDonem with { NationalId = BaskaTc }))).RecordId.Should().Be(digeri.Id);

        var gonderim = Guid.NewGuid();
        await KartAsync(await ofis.YenidenIseAlAsync(guncel, IkinciDonem, gonderim));

        foreach (var (kim, kart) in new[]
        {
            (guncel, IkinciDonem with { JobTitle = "Müdür" }), (digeri, IkinciDonem with { NationalId = BaskaTc }), (digeri, IkinciDonem),
        })
        {
            var sorun = await SorunAsync(await ofis.YenidenIseAlAsync(kim, kart, gonderim));
            (sorun.Status, sorun.Code, sorun.RecordId).Should().Be((409, "already_submitted", acilan.Id));
        }

        (await SayAsync(ofis, "PastEmployments")).Should().Be(1);
        (await ofis.OkuAsync(digeri.Id)).Should().BeEquivalentTo(digeri);
    }

    /// <summary>Günlüğe düşen değerler. Sorgunun süresi sayılmaz: "28" milisaniye, ayrılış nedeni sanılırdı.</summary>
    private static IEnumerable<string> Yazilanlar(Gunluk gunluk) => gunluk.Olaylar.SelectMany(o =>
        o.Properties.Where(p => p.Key != "elapsed").Select(p => $"{p.Value}").Append(o.MessageTemplate.Text).Append($"{o.Exception}"));

    private static async Task<string> KartHatasiAsync(HttpResponseMessage yanit, string alan)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.BadRequest, await yanit.Content.ReadAsStringAsync());
        var hata = (await yanit.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Should().ContainSingle().Subject;
        hata.Key.Should().Be(alan);
        return hata.Value.Single();
    }
}
