using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Tests.Integration.Platform;

public sealed class PlatformVeritabaniTests(PlatformVeritabaniFiksturu fikstur)
    : IClassFixture<PlatformVeritabaniFiksturu>
{
    private static readonly DateOnly OnayTarihi = new(2026, 12, 24);
    private static readonly DateTime Simdi = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task BosVeritabani_MigrationlarlaKurulur_VeModelleAynidir()
    {
        await using var baglam = fikstur.YeniBaglam();

        var bekleyenler = await baglam.Database.GetPendingMigrationsAsync();

        bekleyenler.Should().BeEmpty();
        baglam.Database.HasPendingModelChanges().Should().BeFalse("model değişince migration da yazılmalı");
    }

    [Theory]
    [InlineData("Ekipzen_deneme1", "Ekipzen_deneme1")]
    [InlineData("Ekipzen_deneme2", "EKIPZEN_DENEME2")]
    public async Task AyniVeritabaniAdi_IkiFirmayaYazilamaz(string ilk, string ikinci)
    {
        await FirmaEkleAsync(ilk);

        var ekle = () => FirmaEkleAsync(ikinci);

        await VeritabaniReddederAsync(ekle, "IX_Tenants_DatabaseName");
    }

    [Fact]
    public async Task AyniEposta_IkiHesabaYazilamaz()
    {
        var eposta = YeniEposta();
        await KisiEkleAsync(eposta);

        var ekle = () => KisiEkleAsync(eposta);

        await VeritabaniReddederAsync(ekle, "EmailIndex");
    }

    [Fact]
    public async Task AyniKisiye_AyniFirmadaIkinciAcikErisimYazilamaz()
    {
        var (kisi, firma) = await KisiVeFirmaAsync();
        await ErisimEkleAsync(TenantAccess.ForCompanyAdmin(kisi, firma, Simdi));

        var ekle = () => ErisimEkleAsync(
            TenantAccess.ForAdvisor(kisi, firma, "Ayşe Yılmaz", OnayTarihi, Simdi));

        await VeritabaniReddederAsync(ekle, "IX_TenantAccesses_UserId_TenantId");
    }

    /// <summary>Aynı kişi aynı firmada hem yetkili hem çalışan olabilir; iki personelin girişi ya da bir personelin iki girişi olamaz.</summary>
    [Fact]
    public async Task CalisanErisimi_YetkiliyleBirlikteDurur_KisiVePersonelBasinaTektir()
    {
        var (kisi, firma) = await KisiVeFirmaAsync();
        var baskasi = await KisiEkleAsync(YeniEposta());
        await ErisimEkleAsync(TenantAccess.ForCompanyAdmin(kisi, firma, Simdi));
        await ErisimEkleAsync(TenantAccess.ForEmployee(kisi, firma, 7, Simdi, baskasi));

        var ikinciPersonel = () => ErisimEkleAsync(TenantAccess.ForEmployee(kisi, firma, 8, Simdi, baskasi));
        var ikinciKisi = () => ErisimEkleAsync(TenantAccess.ForEmployee(baskasi, firma, 7, Simdi, kisi));

        await VeritabaniReddederAsync(ikinciPersonel, "IX_TenantAccesses_UserId_TenantId_Employee");
        await VeritabaniReddederAsync(ikinciKisi, "IX_TenantAccesses_TenantId_EmployeeId");
    }

    [Theory]
    [InlineData("Employee", null, "CK_TenantAccesses_Employee")]
    [InlineData("CompanyAdmin", 7, "CK_TenantAccesses_Employee")]
    [InlineData("YeniRol", null, "CK_TenantAccesses_Consent")]
    public async Task RoluyleUyusmayanErisim_DogrudanSqlIleDeYazilamaz(string rol, int? personel, string kural)
    {
        var (kisi, firma) = await KisiVeFirmaAsync();
        await using var baglam = fikstur.YeniBaglam();

        var ekle = () => baglam.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO TenantAccesses (UserId, TenantId, Role, EmployeeId, GrantedByUserId, GrantedAtUtc)
             VALUES ({kisi}, {firma}, {rol}, {personel}, {kisi}, {Simdi})
             """);

        (await ekle.Should().ThrowAsync<SqlException>()).Which.Message.Should().Contain(kural);
    }

    [Fact]
    public async Task AyniSureHaberi_AyniKisiyeIkinciKezYazilamaz()
    {
        var (kisi, firma) = await KisiVeFirmaAsync();
        await HaberEkleAsync(basamak: 30);
        await HaberEkleAsync(basamak: 7);

        var ekle = () => HaberEkleAsync(basamak: 7);

        await VeritabaniReddederAsync(ekle, "IX_SentExpiryReminders");

        async Task HaberEkleAsync(int basamak)
        {
            await using var baglam = fikstur.YeniBaglam();
            baglam.Add(new SentExpiryReminder
            {
                UserId = kisi, TenantId = firma, DocumentId = 1, ExpiresOn = OnayTarihi, Stage = basamak, SentAtUtc = Simdi,
            });
            await baglam.SaveChangesAsync();
        }
    }

    /// <summary>Kilit bir gün atlansa bile firmanın bir kişisi aynı gün iki hatırlatma alamaz.</summary>
    [Fact]
    public async Task AyniGun_AyniKisiyeAyniFirmaIcinIkinciHatirlatmaYazilamaz()
    {
        var (kisi, firma) = await KisiVeFirmaAsync();
        await EkleAsync(new DateOnly(2026, 12, 29));
        await EkleAsync(new DateOnly(2026, 12, 30));

        var ekle = () => EkleAsync(new DateOnly(2026, 12, 30));

        await VeritabaniReddederAsync(ekle, "IX_SentReminders_TenantId_UserId_SentOn");

        async Task EkleAsync(DateOnly gun)
        {
            await using var baglam = fikstur.YeniBaglam();
            baglam.Add(new SentReminder { UserId = kisi, TenantId = firma, Role = AccessRole.CompanyAdmin, SentOn = gun });
            await baglam.SaveChangesAsync();
        }
    }

    /// <summary>"Bütün firmalar" satırında firma boştur; boş değer de iki kez yazılamaz.</summary>
    [Theory]
    [InlineData(ReminderCategories.MonthClosing, "IX_MutedReminders_UserId_TenantId_Category")]
    [InlineData(ReminderCategories.MonthClosing | ReminderCategories.DocumentExpiry, "CK_MutedReminders_Category")]
    public async Task Secim_IkiKezYaDaBirlesikYazilamaz(ReminderCategories tur, string kural)
    {
        var (kisi, _) = await KisiVeFirmaAsync();
        await EkleAsync(ReminderCategories.MonthClosing);

        var ekle = () => EkleAsync(tur);

        await VeritabaniReddederAsync(ekle, kural);

        async Task EkleAsync(ReminderCategories yazilan)
        {
            await using var baglam = fikstur.YeniBaglam();
            baglam.Add(new MutedReminder { UserId = kisi, TenantId = null, Category = yazilan });
            await baglam.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task ErisimKapatilinca_AyniKisiyeYenisiAcilabilir()
    {
        var (kisi, firma) = await KisiVeFirmaAsync();
        var kapali = TenantAccess.ForAdvisor(kisi, firma, "Ayşe Yılmaz", OnayTarihi, Simdi);
        kapali.Revoke(Simdi.AddDays(1));
        await ErisimEkleAsync(kapali);

        await ErisimEkleAsync(TenantAccess.ForAdvisor(kisi, firma, "Ayşe Yılmaz", OnayTarihi, Simdi.AddDays(2)));

        await using var baglam = fikstur.YeniBaglam();
        var kayitlar = await baglam.TenantAccesses.Where(e => e.UserId == kisi).ToListAsync();
        kayitlar.Should().HaveCount(2).And.OnlyContain(e => e.ConsentDate == OnayTarihi);
    }

    [Theory]
    [InlineData(null, "2026-12-24")]
    [InlineData("  ", "2026-12-24")]
    [InlineData("Ayşe Yılmaz", null)]
    public async Task OnaysizMusavirErisimi_DogrudanSqlIleDeYazilamaz(string? onayVeren, string? onayTarihi)
    {
        var (kisi, firma) = await KisiVeFirmaAsync();
        await using var baglam = fikstur.YeniBaglam();

        var ekle = () => baglam.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO TenantAccesses (UserId, TenantId, Role, ConsentGivenBy, ConsentDate, GrantedAtUtc)
             VALUES ({kisi}, {firma}, N'Advisor', {onayVeren}, {onayTarihi}, {Simdi})
             """);

        (await ekle.Should().ThrowAsync<SqlException>())
            .Which.Message.Should().Contain("CK_TenantAccesses_Consent");
    }

    private static string YeniEposta() => $"{Guid.NewGuid():N}@ornek.local";

    private static async Task VeritabaniReddederAsync(Func<Task> islem, string kural)
    {
        var hata = await islem.Should().ThrowAsync<DbUpdateException>();
        hata.Which.InnerException.Should().BeOfType<SqlException>()
            .Which.Message.Should().Contain(kural);
    }

    private async Task<(string Kisi, int Firma)> KisiVeFirmaAsync() =>
        (await KisiEkleAsync(YeniEposta()), await FirmaEkleAsync($"Ekipzen_{Guid.NewGuid():N}"));

    private async Task<string> KisiEkleAsync(string eposta)
    {
        var kisi = new PlatformUser
        {
            DisplayName = "Deneme Kişisi",
            UserName = Guid.NewGuid().ToString("N"),
            Email = eposta,
            NormalizedEmail = eposta.ToUpperInvariant(),
        };
        await EkleAsync(kisi);
        return kisi.Id;
    }

    private async Task<int> FirmaEkleAsync(string veritabaniAdi)
    {
        var firma = new Tenant
        {
            Name = "Deneme Ltd.",
            DatabaseName = veritabaniAdi,
            DatabaseStamp = Guid.NewGuid(),
            CreatedAtUtc = Simdi,
        };
        await EkleAsync(firma);
        return firma.Id;
    }

    private Task ErisimEkleAsync(TenantAccess erisim) => EkleAsync(erisim);

    private async Task EkleAsync(object kayit)
    {
        await using var baglam = fikstur.YeniBaglam();
        baglam.Add(kayit);
        await baglam.SaveChangesAsync();
    }
}
