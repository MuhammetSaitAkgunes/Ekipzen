using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Hosting;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ekipzen.Tests.Integration.Saklama;

/// <summary>
/// Silme sürerken gelen istekler ve yarıda kalan silme. Sonuç hep ikisinden biridir: belge bütünüyle durur ya da bütünüyle
/// silinmiştir; yalnız dosyası bekliyorsa bu listede görünür ve yinelenince tamamlanır.
/// </summary>
public sealed class AyniAndaSilmeTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string KayitYazan = "INSERT INTO [DocumentErasures]";
    private static readonly DateOnly YeniGiris = new(2020, 1, 6);

    /// <summary>Kabul ölçütü: iki yetkili aynı belgeleri aynı anda siler; ikisi de başarılıdır, her belgenin tek kaydı olur.</summary>
    [Fact]
    public async Task IkiYetkiliAyniAndaSiler_TekKayitOlur()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo", "diploma", "sgk_entry");

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => firma.SilDeneAsync(personel, [.. belgeler])));

        yanitlar.Should().OnlyContain(y => y.StatusCode == HttpStatusCode.OK);
        firma.Dosyalar().Should().BeEmpty();
        (await firma.SilinenlerAsync()).Items.Should().HaveCount(3).And.OnlyContain(k => k.FileRemovedAtUtc != null);
    }

    /// <summary>İki yetkili kesişen seçimler yapar: ikincinin henüz silinmemiş belgesi de silinir.</summary>
    [Fact]
    public async Task KesisenSecimler_IkisiDeTamamlanir()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo", "diploma", "sgk_entry");

        await Task.WhenAll(firma.SilAsync(personel, belgeler[0], belgeler[1]), firma.SilAsync(personel, belgeler[1], belgeler[2]));

        (firma.Dosyalar().Length, await firma.SayAsync("DocumentErasures")).Should().Be((0, 3));
    }

    /// <summary>Açılış kaydını yazarken gelen silme onu bekler: dosya verilir, kaydı vardır, sonra belge silinir.</summary>
    [Fact]
    public async Task AcilisKaydiYazilirkenSilme_Bekler()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo");
        var durak = new Durak();
        await using var uygulama = firma.Uygulama(new KomutuBekleten(durak, "INSERT INTO [DocumentOpenings]"));

        var acan = firma.Uygulamada(uygulama).DosyaAsync(personel, belgeler[0].Id);
        await durak.VarildiAsync();
        var silen = firma.SilAsync(personel, [.. belgeler]);
        await Task.Delay(300);
        silen.IsCompleted.Should().BeFalse();
        firma.Dosyalar().Should().HaveCount(1);
        durak.Birak();

        (await (await acan).Content.ReadAsByteArrayAsync()).Should().Equal(Kisi.Pdf);
        (await silen).Should().Be(0);
        (firma.Dosyalar().Length, await firma.SayAsync("DocumentOpenings")).Should().Be((0, 1));
    }

    /// <summary>Kabul ölçütü: dosya okunduktan sonra belge silindiyse indirilemez; silinmiş belge kimseye verilmez.</summary>
    [Fact]
    public async Task DosyaOkunduktanSonraSilinirse_Verilmez()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo");
        var durak = new Durak();

        // Dosya okunduktan sonraki ilk sorgu, belgenin hâlâ durup durmadığına bakar.
        await using var uygulama = firma.Uygulama(new KomutuBekleten(durak, "WHEN EXISTS"));

        var acan = firma.Uygulamada(uygulama).DosyaAsync(personel, belgeler[0].Id);
        await durak.VarildiAsync();
        (await firma.SilAsync(personel, [.. belgeler])).Should().Be(0);
        durak.Birak();

        (await acan).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firma.SayAsync("DocumentOpenings")).Should().Be(0);
    }

    /// <summary>Kabul ölçütü: kişi belgeye bakarken belge düzeltilir ya da geri çekilirse hiçbiri silinmez, yeniden bakması istenir.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SilinirkenDuzeltilenBelge_Silinmez(bool silmeBasladiktanSonra)
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo", "diploma");
        var belge = (await firma.Yetkili.ArsivAsync(personel)).Single(b => b.Id == belgeler[0].Id);
        var durak = new Durak();
        await using var uygulama = firma.Uygulama(new KomutuBekleten(durak, KayitYazan));

        Task<HttpResponseMessage>? silen = null;
        if (silmeBasladiktanSonra)
        {
            silen = firma.Uygulamada(uygulama).SilDeneAsync(personel, [.. belgeler]);
            await durak.VarildiAsync();
        }

        (await firma.DuzeltAsync(personel, belge, "başka kişinin")).EnsureSuccessStatusCode();
        durak.Birak();

        await Saklamalar.ReddedilirAsync(await (silen ?? firma.SilDeneAsync(personel, [.. belgeler])), "record_changed");
        (firma.Dosyalar().Length, await firma.SayAsync("DocumentErasures")).Should().Be((2, 0));
        (await firma.Yetkili.ArsivAsync(personel)).Should().HaveCount(2);
    }

    /// <summary>Kabul ölçütü: silme önce davrandıysa düzeltme ve geri çekme silinmiş belgeyi geri getirmez.</summary>
    [Fact]
    public async Task SilindiktenSonraGelenDuzeltme_BelgeyiGetirmez()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo");
        var belge = (await firma.Yetkili.ArsivAsync(personel)).Single();
        var durak = new Durak();
        await using var uygulama = firma.Uygulama(new KomutuBekleten(durak, "UPDATE [EmployeeDocuments]"));

        var duzelten = firma.Uygulamada(uygulama).DuzeltAsync(personel, belge, "geç kalan");
        await durak.VarildiAsync();
        await firma.SilAsync(personel, [.. belgeler]);
        durak.Birak();

        (await duzelten).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await firma.GeriCekAsync(personel, belge.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firma.TablolarAsync()).Should().NotContain("CfDJ8");
    }

    /// <summary>Kabul ölçütü: silme sürerken gelen yeniden işe alma bekler; önce işe alma başladıysa hiçbir belge silinmez.</summary>
    [Fact]
    public async Task YenidenIseAlma_SilmeyleSirayaGirer()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo");
        var durak = new Durak();
        await using var uygulama = firma.Uygulama(new KomutuBekleten(durak, KayitYazan));

        var silen = firma.Uygulamada(uygulama).SilAsync(personel, [.. belgeler]);
        await durak.VarildiAsync();
        var alan = firma.Yetkili.YenidenIseAlAsync(personel, YeniGiris);
        await Task.Delay(300);
        alan.IsCompleted.Should().BeFalse();
        durak.Birak();
        (await silen).Should().Be(0);
        await alan;

        var (oteki, belgeleri) = await AyrilanAsync(firma, "photo");
        await using var baglanti = new SqlConnection(TestSunucusu.BaglantiDizesi(firma.Veritabani));
        await baglanti.OpenAsync();
        await using var iseAlma = await baglanti.BeginTransactionAsync();
        await using var yazan = new SqlCommand(
            $"UPDATE Employees SET TerminationDate = NULL WHERE Id = {oteki}", baglanti, (SqlTransaction)iseAlma);
        await yazan.ExecuteNonQueryAsync();
        var sonra = firma.SilDeneAsync(oteki, [.. belgeleri]);
        await Task.Delay(300);
        sonra.IsCompleted.Should().BeFalse("kesinleşmemiş işe almanın sonucunu bekler");
        await iseAlma.CommitAsync();

        await Saklamalar.ReddedilirAsync(await sonra, "retention_not_over");
        firma.Dosyalar().Should().HaveCount(1);
    }

    /// <summary>Kabul ölçütü: bekleyen gönderi silinirken kabul edilemez; önce kabul edildiyse gönderi olarak silinemez.</summary>
    [Fact]
    public async Task GonderininKabulu_SilmeyleSirayaGirer()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var calisan = await firma.Yetkili.CalisanAsync(await firma.Yetkili.PersonelEkleAsync(giris: Saklamalar.Giris));
        await calisan.GonderAsync("photo");
        await calisan.GonderAsync("diploma");
        await firma.Yetkili.CikisYazAsync(calisan.Personel, Saklamalar.EskiAyrilis);
        var belgeler = await firma.DolanlarAsync(calisan.Personel);
        var durak = new Durak();
        await using var uygulama = firma.Uygulama(new KomutuBekleten(durak, KayitYazan));

        var silen = firma.Uygulamada(uygulama).SilAsync(calisan.Personel, belgeler[0]);
        await durak.VarildiAsync();
        var kabul = firma.Yetkili.KabulAsync(calisan.Personel, belgeler[0].Id, new DocumentDetails { Type = "photo" });
        await Task.Delay(300);
        kabul.IsCompleted.Should().BeFalse();
        durak.Birak();

        await silen;
        (await kabul).IsSuccessStatusCode.Should().BeFalse();
        (await firma.Yetkili.ArsivAsync(calisan.Personel)).Should().BeEmpty();

        (await firma.Yetkili.KabulAsync(calisan.Personel, belgeler[1].Id, new DocumentDetails { Type = "diploma" })).EnsureSuccessStatusCode();
        await Saklamalar.ReddedilirAsync(await firma.SilDeneAsync(calisan.Personel, belgeler[1]), "record_changed");
        firma.Dosyalar().Should().HaveCount(1);
    }

    /// <summary>Kabul ölçütü: dosya diskten kaldırılamazsa belge yine de hiçbir yerden açılmaz; bekleyen dosya görünür ve yinelenince gider.</summary>
    [Fact]
    public async Task KaldirilamayanDosya_BekleyenlerdeGorunur_SonraTamamlanir()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo", "diploma");
        var takilan = await firma.DosyaYoluAsync(belgeler[0].Id);
        File.Move(takilan, $"{takilan}.saklanan");
        Directory.CreateDirectory(takilan);

        (await firma.SilAsync(personel, [.. belgeler])).Should().Be(1);

        (await firma.DosyaAsync(personel, belgeler[0].Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var bekleyen = (await firma.SilinenlerAsync("?unfinished=true")).Items.Should().ContainSingle().Which;
        (bekleyen.Type, bekleyen.FileRemovedAtUtc).Should().Be(("photo", null));
        (await firma.SilinenlerAsync()).Items.Should().HaveCount(2);
        (await firma.TamamlaAsync()).Should().Be(1);

        Directory.Delete(takilan);
        File.Move($"{takilan}.saklanan", takilan);
        (await firma.TamamlaAsync()).Should().Be(0);

        firma.Dosyalar().Should().BeEmpty();
        (await firma.SilinenlerAsync("?unfinished=true")).Items.Should().BeEmpty();
        (await firma.TamamlaAsync()).Should().Be(0, "bitmiş işin yinelenmesi zararsızdır");
    }

    /// <summary>
    /// Kabul ölçütü: belge yanlış klasöre bakılırken silindiyse dosyası "kaldırıldı" sayılmıştır; asıl klasör geri gelince
    /// tamamlama da sonraki silme de onu bulup kaldırır. Yerinde olmayan dosya günlüğe uyarı yazar.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SonradanGeriGelenDosya_DaKaldirilir(bool tamamlayarak)
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo", "diploma");
        var gunluk = new Gunluk();
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton<ILogEventSink>(gunluk));
        var dosya = await firma.DosyaYoluAsync(belgeler[0].Id);
        var numara = $"{Guid.Parse(Path.GetFileName(dosya))}";
        File.Move(dosya, $"{dosya}.saklanan");

        (await firma.Uygulamada(uygulama).SilAsync(personel, belgeler[0])).Should().Be(0);
        gunluk.Olaylar.Should().ContainSingle(o => o.Level == LogEventLevel.Warning && o.RenderMessage().Contains(numara)
            && o.RenderMessage().Contains("yerinde yoktu"));

        File.Move($"{dosya}.saklanan", dosya);
        (tamamlayarak ? await firma.TamamlaAsync() : await firma.SilAsync(personel, belgeler[1])).Should().Be(0);

        firma.Dosyalar().Should().HaveCount(tamamlayarak ? 1 : 0).And.NotContain(dosya);
    }

    /// <summary>Kabul ölçütü: onay yazıldıktan sonra sayfadan ayrılan kişinin belgesinin dosyası yine de kaldırılır.</summary>
    [Fact]
    public async Task OnaydanSonraBirakilanIstek_DosyayiYineKaldirir()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo");
        var durak = new Durak();
        await using var uygulama = firma.Uygulama(new KayittanSonraBekleten(durak));
        using var istemci = uygulama.CreateClient();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", firma.Yetkili.Token);
        using var birak = new CancellationTokenSource();

        var istek = istemci.PostAsJsonAsync(
            $"{firma.Yetkili.Adres}/personel/{personel}/saklama-suresi/sil", Saklamalar.Istek(belgeler), FirmaFiksturu.Json, birak.Token);
        await durak.VarildiAsync();
        firma.Dosyalar().Should().HaveCount(1);
        await birak.CancelAsync();
        durak.Birak();
        await istek.Invoking(i => i).Should().ThrowAsync<OperationCanceledException>();

        await KimlikFiksturu.OlanaKadarAsync(() => firma.Dosyalar().Length == 0);
        await KimlikFiksturu.OlanaKadarAsync(() => firma.SilinenlerAsync("?unfinished=true").GetAwaiter().GetResult().Total == 0);
    }

    /// <summary>Belge diski bağlı değilse dosya kaldırılmış sayılmaz: disk geri gelince içinde duruyor olurdu.</summary>
    [Fact]
    public async Task DiskBagliDegilse_DosyaKaldirilmisSayilmaz()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo");
        Directory.Move(firma.Klasor, $"{firma.Klasor}-ayrik");

        (await firma.SilAsync(personel, [.. belgeler])).Should().Be(1);

        Directory.Move($"{firma.Klasor}-ayrik", firma.Klasor);
        firma.Dosyalar().Should().HaveCount(1);
        (await firma.SilAsync(personel, [.. belgeler])).Should().Be(0, "aynı istek yinelenir");
        (firma.Dosyalar().Length, await firma.SayAsync("DocumentErasures")).Should().Be((0, 1));
    }

    /// <summary>Kabul ölçütü: kayıt yazılamadıysa hiçbir şey silinmemiştir.</summary>
    [Fact]
    public async Task KayitYazilamazsa_HicbirSeySilinmez()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo", "diploma");
        var once = await firma.TablolarAsync();
        await using var uygulama = firma.Uygulama(new KomutuDegistiren(KayitYazan, "SELECT 1/0"));

        (await firma.Uygulamada(uygulama).SilDeneAsync(personel, [.. belgeler])).StatusCode.Should().Be(HttpStatusCode.InternalServerError);

        (await firma.TablolarAsync()).Should().Be(once);
        firma.Dosyalar().Should().HaveCount(2);
        (await firma.DolanlarAsync(personel)).Should().BeEquivalentTo(belgeler);
    }

    /// <summary>
    /// Kabul ölçütü: onay kesinleştikten sonra kesilirse belge silinmiş, dosyası bekler durumdadır; aynı istek ikinci kayıt
    /// yazmadan dosyayı da kaldırır.
    /// </summary>
    [Fact]
    public async Task OnaydanSonraKesilen_AyniIstekleTamamlanir()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo", "diploma");
        await using var uygulama = firma.Uygulama(new KayittanSonraKoparan());

        (await firma.Uygulamada(uygulama).SilDeneAsync(personel, [.. belgeler])).IsSuccessStatusCode.Should().BeFalse();

        firma.Dosyalar().Should().HaveCount(2);
        (await firma.DolanlarAsync(personel)).Should().BeEmpty();
        (await firma.DosyaAsync(personel, belgeler[0].Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firma.SilinenlerAsync("?unfinished=true")).Total.Should().Be(2);

        (await firma.SilAsync(personel, [.. belgeler])).Should().Be(0);
        (firma.Dosyalar().Length, await firma.SayAsync("DocumentErasures")).Should().Be((0, 2));
    }

    /// <summary>Dosya kaldırıldı ama bu yazılamadan kesildi: yinelenen istek olmayan dosyayı kaldırılmış sayar.</summary>
    [Fact]
    public async Task DosyaKaldirildiktanSonraKesilen_AyniIstekleTamamlanir()
    {
        var (firma, personel, belgeler) = await SuresiDolanAsync("photo");
        await using var uygulama = firma.Uygulama(new KomutuDegistiren("[FileRemovedAtUtc] =", "SELECT 1/0"));

        (await firma.Uygulamada(uygulama).SilDeneAsync(personel, [.. belgeler])).IsSuccessStatusCode.Should().BeFalse();
        firma.Dosyalar().Should().BeEmpty();
        (await firma.SilinenlerAsync("?unfinished=true")).Total.Should().Be(1);

        (await firma.SilAsync(personel, [.. belgeler])).Should().Be(0);
        (await firma.SilinenlerAsync("?unfinished=true")).Total.Should().Be(0);
    }

    /// <summary>
    /// Silen, açan, düzelten, tamamlayan ve yeniden işe alan istekler aynı anda: hiçbiri kilitlenmez. Belge ya durur ve
    /// dosyası da vardır ya da silinmiştir ve dosyası yoktur.
    /// </summary>
    [Fact]
    public async Task HepsiAyniAnda_BelgeYaDururYaSilinir()
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var kisiler = new List<(int Personel, IReadOnlyList<ExpiredDocumentDto> Belgeler, EmployeeDocumentDto Belge)>();
        for (var i = 0; i < 6; i++)
        {
            var (personel, belgeler) = await AyrilanAsync(firma, "photo", "diploma", "sgk_entry");
            kisiler.Add((personel, belgeler, (await firma.Yetkili.ArsivAsync(personel)).Single(b => b.Id == belgeler[1].Id)));
        }

        var alma = kisiler.Take(2).Select(k => firma.Yetkili.YenidenIseAlAsync(k.Personel, YeniGiris)).ToList();
        var istekler = kisiler.SelectMany(k => new[]
        {
            firma.SilDeneAsync(k.Personel, [.. k.Belgeler]),
            firma.DosyaAsync(k.Personel, k.Belgeler[0].Id),
            firma.DuzeltAsync(k.Personel, k.Belge, "aynı anda"),
            firma.SilDeneAsync(k.Personel, k.Belgeler[2], k.Belgeler[0]),
            firma.DosyaAsync(k.Personel, k.Belgeler[1].Id),
        }).Append(firma.Yetkili.PostaAsync("saklama-suresi/tamamla")).ToList();
        await Task.WhenAll(alma);
        var yanitlar = await Task.WhenAll(istekler);

        yanitlar.Select(y => y.StatusCode).Should().OnlyContain(kod =>
            kod == HttpStatusCode.OK || kod == HttpStatusCode.NotFound || kod == HttpStatusCode.Conflict);
        await firma.TamamlaAsync();
        var duran = 0;
        foreach (var (personel, _, _) in kisiler)
        {
            foreach (var belge in await firma.Yetkili.ArsivAsync(personel))
            {
                (await firma.DosyaAsync(personel, belge.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
                duran++;
            }
        }

        (firma.Dosyalar().Length, await firma.SayAsync("DocumentErasures")).Should().Be((duran, 18 - duran));
    }

    private async Task<(Saklamalar Firma, int Personel, IReadOnlyList<ExpiredDocumentDto> Belgeler)> SuresiDolanAsync(
        params string[] turler)
    {
        var firma = await Saklamalar.KurAsync(fikstur);
        var (personel, belgeler) = await AyrilanAsync(firma, turler);
        return (firma, personel, belgeler);
    }

    private static async Task<(int Personel, IReadOnlyList<ExpiredDocumentDto> Belgeler)> AyrilanAsync(
        Saklamalar firma, params string[] turler)
    {
        var personel = await firma.AyrilanAsync(turler: turler);
        return (personel, await firma.DolanlarAsync(personel));
    }
}
