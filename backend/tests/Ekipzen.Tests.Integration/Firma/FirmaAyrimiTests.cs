using Ekipzen.Domain.Common;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Tenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Firma;

/// <summary>
/// Firma veritabanında henüz ürün tablosu yok. Ayrım, yalnız testte modele eklenen bir tabloyla
/// denenir; süzgeci ve damgayı yine üretim bağlamı kurar.
/// </summary>
public sealed class FirmaAyrimiTests(FirmaFiksturu fikstur) : IClassFixture<FirmaFiksturu>
{
    private const string TabloAc =
        "CREATE TABLE DenemeKaydi (Id int IDENTITY PRIMARY KEY, TenantId int NOT NULL, Ad nvarchar(50) NOT NULL)";

    [Fact]
    public async Task FirmaSecilmeden_FirmaVeritabaniAcilamaz()
    {
        await using var kapsam = fikstur.Kimlik.Uygulama.Services.CreateAsyncScope();

        var coz = () => kapsam.ServiceProvider.GetRequiredService<TenantDbContext>();

        coz.Should().Throw<InvalidOperationException>().WithMessage("*Firma seçilmeden*");
    }

    /// <summary>Bağlantı bir şekilde kurulmuş olsa da süzgeç boş liste değil hata verir.</summary>
    [Fact]
    public async Task FirmaBelliDegilken_SorguBosListeDegil_HataVerir()
    {
        var firma = await TabloluFirmaAsync();
        var secenekler = new DbContextOptionsBuilder<TenantDbContext>();
        secenekler.UseTenantDatabase(TestSunucusu.BaglantiDizesi(firma.DatabaseName))
            .ReplaceService<IModelCustomizer, DenemeTablosuEkleyen>();
        await using var baglam = new TenantDbContext(secenekler.Options, new CurrentTenant());

        var sorgula = () => baglam.Set<DenemeKaydi>().ToListAsync();

        (await sorgula.Should().ThrowAsync<InvalidOperationException>())
            .Which.GetBaseException().Message.Should().Contain("Firma seçilmeden");
    }

    [Fact]
    public async Task IkiFirma_KendiVeritabaninaYazar_BirbiriniGormez()
    {
        var a = await TabloluFirmaAsync();
        var b = await TabloluFirmaAsync();
        await using var uygulama = DenemeUygulamasi();

        await EkleAsync(uygulama, a.Id, "A'nın kaydı");
        await EkleAsync(uygulama, b.Id, "B'nin kaydı");

        (await AdlarAsync(uygulama, a.Id)).Should().Equal("A'nın kaydı");
        (await AdlarAsync(uygulama, b.Id)).Should().Equal("B'nin kaydı");

        // Süzgeçten bağımsız: kayıt gerçekten kendi veritabanında ve kendi numarasıyla.
        (await TestSunucusu.OkuAsync<int>(a.DatabaseName, "SELECT SUM(TenantId) FROM DenemeKaydi")).Should().Be(a.Id);
        (await TestSunucusu.OkuAsync<int>(b.DatabaseName, "SELECT SUM(TenantId) FROM DenemeKaydi")).Should().Be(b.Id);
    }

    [Fact]
    public async Task AyniVeritabanindakiBaskaFirmaninSatiri_GorunmezVeSilinemez()
    {
        var firma = await TabloluFirmaAsync();
        await using var uygulama = DenemeUygulamasi();
        await EkleAsync(uygulama, firma.Id, "bizim");
        await TestSunucusu.CalistirAsync(
            firma.DatabaseName, $"INSERT INTO DenemeKaydi (TenantId, Ad) VALUES ({firma.Id + 1}, N'başkasının')");

        (await AdlarAsync(uygulama, firma.Id)).Should().Equal("bizim");
        await using (var kapsam = await AcAsync(uygulama, firma.Id))
        {
            (await Kayitlar(kapsam).ExecuteDeleteAsync()).Should().Be(1);
        }

        (await TestSunucusu.OkuAsync<string>(firma.DatabaseName, "SELECT Ad FROM DenemeKaydi")).Should().Be("başkasının");
    }

    [Theory]
    [InlineData(EntityState.Added)]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task BaskaFirmaninKaydi_Yazilamaz(EntityState durum)
    {
        var firma = await TabloluFirmaAsync();
        await using var uygulama = DenemeUygulamasi();
        await using var kapsam = await AcAsync(uygulama, firma.Id);
        var baglam = kapsam.ServiceProvider.GetRequiredService<TenantDbContext>();
        var kayit = baglam.Entry(new DenemeKaydi { Id = durum == EntityState.Added ? 0 : 1, Ad = "sızan" });
        kayit.Property(k => k.TenantId).CurrentValue = firma.Id + 1;
        kayit.State = durum;

        var kaydet = () => baglam.SaveChangesAsync();
        var kaydetEszamanli = () => baglam.SaveChanges();

        await kaydet.Should().ThrowAsync<InvalidOperationException>().WithMessage("Başka bir firmanın kaydı*");
        kaydetEszamanli.Should().Throw<InvalidOperationException>().WithMessage("Başka bir firmanın kaydı*");
    }

    [Theory]
    [InlineData(TenantStatus.Provisioning)]
    [InlineData(TenantStatus.Frozen)]
    public async Task AcikOlmayanFirma_Secilemez(TenantStatus durum)
    {
        var firma = await fikstur.KuruluFirmaAsync();
        await fikstur.DurumYazAsync(firma.Id, durum);

        await AcilmazAsync(firma.Id, $"*{durum}*");
    }

    [Fact]
    public Task OlmayanFirma_Secilemez() => AcilmazAsync(int.MaxValue, "*kaydı yok*");

    /// <summary>Yedekten yanlış veritabanına dönüş ya da elle değişmiş ad: numara tutsa da damga tutmaz.</summary>
    [Fact]
    public async Task BaskaFirmaninVeritabaninaBaglananKayit_Secilemez()
    {
        var a = await fikstur.KuruluFirmaAsync();
        var b = await fikstur.KuruluFirmaAsync();
        await TestSunucusu.CalistirAsync(
            fikstur.Kimlik.Veritabani.Ad,
            $"""
             UPDATE Tenants SET DatabaseName = N'{a.DatabaseName}_eski' WHERE Id = {a.Id};
             UPDATE Tenants SET DatabaseName = N'{a.DatabaseName}' WHERE Id = {b.Id};
             """);

        await AcilmazAsync(b.Id, "*damgası*");
    }

    [Fact]
    public async Task SemasiGerideKalanFirma_Secilemez()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        await TestSunucusu.CalistirAsync(firma.DatabaseName, "DELETE __EFMigrationsHistory");

        await AcilmazAsync(firma.Id, "*şeması*gerisinde*");
    }

    private async Task AcilmazAsync(int firma, string neden)
    {
        var ac = () => AcAsync(fikstur.Kimlik.Uygulama, firma);

        await ac.Should().ThrowAsync<TenantUnavailableException>().WithMessage(neden);
    }

    private async Task<Tenant> TabloluFirmaAsync()
    {
        var firma = await fikstur.KuruluFirmaAsync();
        await TestSunucusu.CalistirAsync(firma.DatabaseName, TabloAc);
        return firma;
    }

    private WebApplicationFactory<Program> DenemeUygulamasi() => fikstur.Kimlik.YeniUygulama(servisler: s =>
        s.ConfigureDbContext<TenantDbContext>(o => o.ReplaceService<IModelCustomizer, DenemeTablosuEkleyen>()));

    private static Task<AsyncServiceScope> AcAsync(WebApplicationFactory<Program> uygulama, int firma) =>
        uygulama.Services.GetRequiredService<TenantScopeFactory>().OpenAsync(firma, CancellationToken.None);

    private static DbSet<DenemeKaydi> Kayitlar(AsyncServiceScope kapsam) =>
        kapsam.ServiceProvider.GetRequiredService<TenantDbContext>().Set<DenemeKaydi>();

    private static async Task EkleAsync(WebApplicationFactory<Program> uygulama, int firma, string ad)
    {
        await using var kapsam = await AcAsync(uygulama, firma);
        Kayitlar(kapsam).Add(new DenemeKaydi { Ad = ad });
        await kapsam.ServiceProvider.GetRequiredService<TenantDbContext>().SaveChangesAsync();
    }

    private static async Task<List<string>> AdlarAsync(WebApplicationFactory<Program> uygulama, int firma)
    {
        await using var kapsam = await AcAsync(uygulama, firma);
        return await Kayitlar(kapsam).Select(k => k.Ad).ToListAsync();
    }

    private sealed class DenemeKaydi : ITenantScoped
    {
        public int Id { get; init; }

        public int TenantId { get; private set; }

        public required string Ad { get; init; }
    }

    /// <summary>Tabloyu üretim yapılandırmasından önce ekler; süzgeç testin değil bağlamın işidir.</summary>
    private sealed class DenemeTablosuEkleyen(ModelCustomizerDependencies bagimliliklar)
        : ModelCustomizer(bagimliliklar)
    {
        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            modelBuilder.Entity<DenemeKaydi>().ToTable("DenemeKaydi");
            base.Customize(modelBuilder, context);
        }
    }
}
