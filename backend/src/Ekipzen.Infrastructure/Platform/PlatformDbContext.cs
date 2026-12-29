using Ekipzen.Domain.Platform;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Platform;

/// <summary>
/// Platform veritabanı: kullanıcı, firma, erişim ve oturum. Firmaların özlük verisini tanımaz;
/// ileride Pixmod ortak çekirdeğine taşınacak parça budur.
/// </summary>
public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options)
    : IdentityUserContext<PlatformUser>(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<TenantAccess> TenantAccesses => Set<TenantAccess>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<UsedTwoFactorCode> UsedTwoFactorCodes => Set<UsedTwoFactorCode>();

    public DbSet<SentExpiryReminder> SentExpiryReminders => Set<SentExpiryReminder>();

    public DbSet<SentReminder> SentReminders => Set<SentReminder>();

    public DbSet<MutedReminder> MutedReminders => Set<MutedReminder>();

    /// <summary>
    /// Kişi satırını işlem bitene kadar kilitler. Girişe, oturuma ya da doğrulama anahtarına dokunan
    /// her işlem buradan başlar; sıra aynı olduğu için aynı kişinin istekleri birbirini bekler ama
    /// kilitlenip kalmaz.
    /// </summary>
    public Task LockUserAsync(string userId, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync(
            $"SELECT 1 FROM AspNetUsers WITH (UPDLOCK) WHERE Id = {userId}", cancellationToken);

    /// <summary>Kilitler ve kilitten önce okunmuş kişiyi tazeler; arada yapılan değişiklik ezilmez.</summary>
    public async Task LockAsync(PlatformUser user, CancellationToken cancellationToken)
    {
        await LockUserAsync(user.Id, cancellationToken);
        await Entry(user).ReloadAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureUser(builder);
        ConfigureTenant(builder);
        ConfigureTenantAccess(builder);
        ConfigureRefreshToken(builder);
        ConfigureUsedTwoFactorCode(builder);
        ConfigureSentExpiryReminder(builder);
        ConfigureSentReminder(builder);
        ConfigureMutedReminder(builder);
    }

    private static void ConfigureUser(ModelBuilder builder) => builder.Entity<PlatformUser>(user =>
    {
        user.Property(u => u.DisplayName).HasMaxLength(128);
        user.Property(u => u.Email).IsRequired();

        // Hesap bu sütunla bulunur; adres karakter karakter aynı olmalı.
        user.Property(u => u.NormalizedEmail).IsRequired().UseCollation("Latin1_General_100_BIN2");

        // Identity bu indeksi benzersiz kurmaz; bir kişinin tek hesabı olması buna dayanır.
        user.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
    });

    private static void ConfigureTenant(ModelBuilder builder) => builder.Entity<Tenant>(tenant =>
    {
        tenant.Property(t => t.Name).HasMaxLength(200);
        tenant.Property(t => t.Status).HasConversion<string>().HasMaxLength(32);

        // Turkish_CI_AS'ta "i" ile "I" farklı harftir, Türkçe olmayan bir sunucuda ise aynı
        // veritabanını gösterir. Bu harmanlama ikisini aynı sayar.
        tenant.Property(t => t.DatabaseName).HasMaxLength(128).UseCollation("Latin1_General_100_CI_AS");
        tenant.HasIndex(t => t.DatabaseName).IsUnique();
    });

    private static void ConfigureTenantAccess(ModelBuilder builder) => builder.Entity<TenantAccess>(access =>
    {
        access.Property(a => a.Role).HasConversion<string>().HasMaxLength(32);
        access.Property(a => a.ConsentGivenBy).HasMaxLength(200);
        access.Property(a => a.GrantedByUserId).HasMaxLength(450);
        access.Property(a => a.RevokedByUserId).HasMaxLength(450);

        access.ToTable(table =>
        {
            // Koşul rolü değil istisnaları adlandırır: ileride eklenecek bir rol de onaysız yazılamaz.
            table.HasCheckConstraint(
                "CK_TenantAccesses_Consent",
                "[Role] IN (N'CompanyAdmin', N'Employee') OR ([ConsentGivenBy] IS NOT NULL AND LEN([ConsentGivenBy]) > 0 AND [ConsentDate] IS NOT NULL)");

            // Personel numarası olmayan çalışan kimin kaydını göreceğini bilemez; öteki rollerde numaranın anlamı yoktur.
            table.HasCheckConstraint(
                "CK_TenantAccesses_Employee",
                "([Role] = N'Employee' AND [EmployeeId] IS NOT NULL AND [GrantedByUserId] IS NOT NULL)"
                + " OR ([Role] <> N'Employee' AND [EmployeeId] IS NULL)");
        });

        // Aynı kişi aynı firmanın hem yetkilisi (ya da müşaviri) hem çalışanı olabilir; her birinden en çok bir tane.
        access.HasIndex(a => new { a.UserId, a.TenantId }, "IX_TenantAccesses_UserId_TenantId")
            .IsUnique().HasFilter("[RevokedAtUtc] IS NULL AND [EmployeeId] IS NULL");
        access.HasIndex(a => new { a.UserId, a.TenantId }, "IX_TenantAccesses_UserId_TenantId_Employee")
            .IsUnique().HasFilter("[RevokedAtUtc] IS NULL AND [EmployeeId] IS NOT NULL");
        // Süzgeçli indeksler kapalı erişimleri içermez; firmanın yabancı anahtarı için ayrı indeks durur.
        access.HasIndex(a => a.TenantId);
        access.HasIndex(a => new { a.TenantId, a.EmployeeId })
            .IsUnique().HasFilter("[RevokedAtUtc] IS NULL AND [EmployeeId] IS NOT NULL");

        access.HasOne<PlatformUser>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        access.HasOne<Tenant>().WithMany().HasForeignKey(a => a.TenantId).OnDelete(DeleteBehavior.Restrict);
    });

    private static void ConfigureRefreshToken(ModelBuilder builder) => builder.Entity<RefreshToken>(token =>
    {
        token.Property(t => t.TokenHash).HasMaxLength(64);
        token.HasIndex(t => t.TokenHash).IsUnique();
        token.HasIndex(t => t.SessionId);

        token.HasOne<PlatformUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    });

    private static void ConfigureUsedTwoFactorCode(ModelBuilder builder) => builder.Entity<UsedTwoFactorCode>(code =>
    {
        code.HasKey(c => new { c.UserId, c.Code });
        code.Property(c => c.Code).HasMaxLength(6);

        code.HasOne<PlatformUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    });

    private static void ConfigureSentExpiryReminder(ModelBuilder builder) => builder.Entity<SentExpiryReminder>(reminder =>
    {
        // Aynı haberin ikinci kez gitmesini kod unutsa bile veritabanı durdurur.
        reminder.HasIndex(r => new { r.TenantId, r.DocumentId, r.UserId, r.ExpiresOn, r.Stage }).IsUnique();

        reminder.HasOne<PlatformUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        reminder.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId).OnDelete(DeleteBehavior.Cascade);
    });

    private static void ConfigureSentReminder(ModelBuilder builder) => builder.Entity<SentReminder>(reminder =>
    {
        reminder.Property(r => r.Role).HasConversion<string>().HasMaxLength(32);
        reminder.Property(r => r.Outcome).HasConversion<string>().HasMaxLength(16);

        // Veritabanı saatin UTC olduğunu tutmaz; işaretsiz dönen saat ekranda üç saat geri görünürdü.
        reminder.Property(r => r.SentAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time, DateTimeKind.Utc));

        // Firmanın bir kişisi aynı gün iki hatırlatma alamaz; kod unutsa bile veritabanı durdurur.
        reminder.HasIndex(r => new { r.TenantId, r.UserId, r.SentOn }).IsUnique();

        reminder.HasOne<PlatformUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        reminder.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId).OnDelete(DeleteBehavior.Cascade);
    });

    private static void ConfigureMutedReminder(ModelBuilder builder) => builder.Entity<MutedReminder>(muted =>
    {
        muted.ToTable(table => table.HasCheckConstraint("CK_MutedReminders_Category", "[Category] IN (1, 2, 4, 8)"));

        // Süzgeç kaldırılır: boş firma da ("bütün firmalar") tür başına bir kez yazılır.
        muted.HasIndex(m => new { m.UserId, m.TenantId, m.Category }).IsUnique().HasFilter(null);

        muted.HasOne<PlatformUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        muted.HasOne<Tenant>().WithMany().HasForeignKey(m => m.TenantId).OnDelete(DeleteBehavior.Cascade);
    });
}
