using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Infrastructure.Tenancy;
using Ekipzen.Tests.Integration.Calisan;
using Ekipzen.Tests.Integration.Firma;
using Ekipzen.Tests.Integration.Kimlik;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Saklama;

/// <summary>Saklama süresi uçlarına firma yetkilisi olarak istekler. Kişiler ve belgeler uydurmadır.</summary>
internal sealed record Saklamalar(FirmaTarafi Yetkili)
{
    public const string Giris = "2000-01-03";

    /// <summary>Ayrılalı yirmi yılı geçti: en uzun alt sınırın da süresi dolmuştur.</summary>
    public static readonly DateOnly EskiAyrilis = new(2005, 6, 30);

    public string Veritabani => Yetkili.Firma.DatabaseName;

    public string Klasor => Path.Combine(Yetkili.Fikstur.Kimlik.BelgeKlasoru, $"{Yetkili.Firma.Id}");

    public static async Task<Saklamalar> KurAsync(FirmaFiksturu fikstur) => new(await FirmaTarafi.YetkiliAsync(fikstur));

    /// <summary>Uygulamayı değiştirir; aynı firma, aynı kişi.</summary>
    public Saklamalar Uygulamada(WebApplicationFactory<Program> uygulama) => new(Yetkili with { Uygulama = uygulama });

    public WebApplicationFactory<Program> Uygulama(params IInterceptor[] araya) => Yetkili.Fikstur.Kimlik.YeniUygulama(
        servisler: s => s.ConfigureDbContext<TenantDbContext>(o => o.AddInterceptors(araya)));

    /// <summary>Belgeleri olan ve <paramref name="ayrilis"/> günü ayrılmış kişi.</summary>
    public async Task<int> AyrilanAsync(DateOnly? ayrilis = null, string ad = "Ayşe", params string[] turler)
    {
        var personel = await Yetkili.PersonelEkleAsync(ad, Giris);
        foreach (var tur in turler)
        {
            await Yetkili.ArsiveEkleAsync(personel, tur, "uydurma açıklama");
        }

        await Yetkili.CikisYazAsync(personel, ayrilis ?? EskiAyrilis);
        return personel;
    }

    public Task<PagedResult<ExpiredPersonDto>> DolanlarAsync(string sorgu = "") =>
        Yetkili.OkuAsync<PagedResult<ExpiredPersonDto>>($"saklama-suresi/dolanlar{sorgu}");

    public async Task<IReadOnlyList<ExpiredDocumentDto>> DolanlarAsync(int personel) =>
        (await DolanlarAsync("?pageSize=100")).Items.SingleOrDefault(k => k.EmployeeId == personel)?.Documents ?? [];

    public Task<PagedResult<ErasureDto>> SilinenlerAsync(string sorgu = "") =>
        Yetkili.OkuAsync<PagedResult<ErasureDto>>($"saklama-suresi/silinenler{sorgu}");

    public Task<HttpResponseMessage> SilDeneAsync(int personel, params ExpiredDocumentDto[] belgeler) =>
        Yetkili.PostaAsync($"personel/{personel}/saklama-suresi/sil", Istek(belgeler));

    public async Task<int> SilAsync(int personel, params ExpiredDocumentDto[] belgeler) =>
        (await Kisi.OkuAsync<ErasureResultDto>(await SilDeneAsync(personel, belgeler))).FilesRemaining;

    public async Task<int> TamamlaAsync() =>
        (await Kisi.OkuAsync<ErasureResultDto>(await Yetkili.PostaAsync("saklama-suresi/tamamla"))).FilesRemaining;

    public Task<RetentionSettingDto> SureAsync() => Yetkili.OkuAsync<RetentionSettingDto>("saklama-suresi");

    public Task<HttpResponseMessage> SureYazDeneAsync(int yil, int? gorulen) => Yetkili.GonderAsync(
        HttpMethod.Put, "saklama-suresi", JsonContent.Create(new { years = yil, seenId = gorulen }));

    public async Task<RetentionSettingDto> SureYazAsync(int yil) =>
        await Kisi.OkuAsync<RetentionSettingDto>(await SureYazDeneAsync(yil, (await SureAsync()).CurrentId));

    public Task<HttpResponseMessage> DosyaAsync(int personel, int belge) => Yetkili.GetirAsync($"personel/{personel}/belgeler/{belge}/dosya");

    public Task<HttpResponseMessage> DuzeltAsync(int personel, EmployeeDocumentDto belge, string aciklama) => Yetkili.GonderAsync(
        HttpMethod.Put, $"personel/{personel}/belgeler/{belge.Id}",
        JsonContent.Create(new { version = belge.Version, document = belge.Document with { Description = aciklama } }));

    public Task<HttpResponseMessage> GeriCekAsync(int personel, int belge) =>
        Yetkili.PostaAsync($"personel/{personel}/belgeler/{belge}/geri-cek", new { reason = "yanlış dosya" });

    public Task<int> SayAsync(string tablo) => TestSunucusu.OkuAsync<int>(Veritabani, $"SELECT COUNT(*) FROM {tablo}");

    public string[] Dosyalar() => Directory.Exists(Klasor) ? Directory.GetFiles(Klasor) : [];

    public async Task<string> DosyaYoluAsync(int belge) => Path.Combine(Klasor, (await TestSunucusu.OkuAsync<Guid>(
        Veritabani, $"SELECT FileId FROM EmployeeDocuments WHERE Id = {belge}")).ToString("N"));

    /// <summary>Belgenin ve gönderinin okunan her sütunu, veritabanında durduğu haliyle.</summary>
    public Task<string> TablolarAsync() => TestSunucusu.OkuAsync<string>(Veritabani, """
        SELECT CONCAT((SELECT * FROM EmployeeDocuments FOR XML PATH), (SELECT * FROM DocumentSubmissions FOR XML PATH),
            (SELECT * FROM DocumentErasures FOR XML PATH))
        """);

    public static async Task ReddedilirAsync(HttpResponseMessage yanit, string kod)
    {
        yanit.StatusCode.Should().Be(HttpStatusCode.Conflict, await yanit.Content.ReadAsStringAsync());
        (await Kisi.SorunAsync(yanit)).Code.Should().Be(kod);
    }

    public static object Istek(IEnumerable<ExpiredDocumentDto> belgeler, bool onay = true) => new
    {
        documents = belgeler.Where(b => b.Version is not null).Select(b => new { id = b.Id, version = b.Version }),
        submissions = belgeler.Where(b => b.Version is null).Select(b => new { id = b.Id, state = $"{b.State}" }),
        confirmedPermanent = onay,
    };
}

internal sealed class SorguSayan : DbCommandInterceptor
{
    public int Sayi { get; set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Sayi++;
        return ValueTask.FromResult(result);
    }
}

/// <summary>Kaydın kesinleşmesinden hemen sonra bekletir.</summary>
internal sealed class KayittanSonraBekleten(Durak durak) : DbTransactionInterceptor
{
    public override Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) => durak.BekleAsync();
}

/// <summary>Yazılan kalıcı olur, sonucu uygulamaya ulaşmadan bağlantı kopar. Yalnız ilk işlemde.</summary>
internal sealed class KayittanSonraKoparan : DbTransactionInterceptor
{
    private int _koptu;

    public override Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
        Interlocked.Exchange(ref _koptu, 1) == 0 ? throw new IOException("Bağlantı kesildi.") : Task.CompletedTask;
}
