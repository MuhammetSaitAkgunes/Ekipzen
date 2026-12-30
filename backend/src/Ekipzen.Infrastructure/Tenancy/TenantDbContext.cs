using System.Reflection;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Common;
using Ekipzen.Infrastructure.Closing;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Tek bir firmanın veritabanı. Hesap tutmaz. Firma zaten kendi veritabanıyla ayrılır;
/// <c>TenantId</c> süzgeci, bağlantı yanlış veritabanına giderse veriyi göstermeyen ikinci korumadır.
/// </summary>
public sealed class TenantDbContext(DbContextOptions<TenantDbContext> options, ICurrentTenant tenant)
    : DbContext(options)
{
    /// <summary>Firma süzgeci. Adlıdır ki kendi süzgeci olan tabloda biri kaldırılırken öteki yerinde kalsın; bunu kaldıran sorgu yazılmaz.</summary>
    internal const string TenantFilter = "Tenant";

    private static readonly MethodInfo AddFilterMethod =
        typeof(TenantDbContext).GetMethod(nameof(AddFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private int TenantId => tenant.Id;

    /// <summary>Ay kilidini tutan işlem; yalnız <see cref="MonthLock"/> yazar.</summary>
    internal Guid? MonthsLockedIn { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        if (ChangeTracker.HasMonthChanges())
        {
            throw new NotSupportedException($"Ayı değiştiren kayıt yalnız {nameof(SaveChangesAsync)} ile yazılır; kapalı aya bakılması gerekir.");
        }

        StampChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <remarks>
    /// Kapalı ayın denetimi tek tek yazan işlemlerde değil burada durur; yeni yazılan bir yol onu atlayamaz
    /// (<see cref="ClosedMonthGuard"/>).
    /// </remarks>
    /// <exception cref="ConflictException">Kayıt kapatılmış bir ayı değiştirirdi.</exception>
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampChanges();
        if (!ChangeTracker.HasMonthChanges())
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        await using var own = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        await this.ShareMonthsAsync(cancellationToken);
        await this.EnsureMonthsOpenAsync(cancellationToken);
        var written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (own is not null)
        {
            await own.CommitAsync(cancellationToken);
        }

        return written;
    }

    /// <remarks>Süzgeç tek tek tablolara değil hepsine buradan eklenir; yeni tabloda unutulamaz.</remarks>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TenantDbContext).Assembly, IsTenantTable);

        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(e => !e.IsOwned()).ToList())
        {
            if (!typeof(ITenantScoped).IsAssignableFrom(entity.ClrType))
            {
                throw new InvalidOperationException(
                    $"{entity.ClrType.Name} firma veritabanına giremez: {nameof(ITenantScoped)} değil.");
            }

            // EF süzgeci yalnız kök tipte kabul eder; türeyen tipler onunkini kullanır.
            if (entity.BaseType is null)
            {
                AddFilterMethod.MakeGenericMethod(entity.ClrType).Invoke(this, [modelBuilder]);
            }
        }
    }

    /// <summary>Firma tablosunun ayarı, tablonun kendi klasöründeki sınıftadır; buraya eklenmesi gerekmez.</summary>
    private static bool IsTenantTable(Type configuration) => configuration.GetInterfaces().Any(i =>
        i.IsGenericType
        && i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>)
        && typeof(ITenantScoped).IsAssignableFrom(i.GenericTypeArguments[0]));

    private void AddFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, ITenantScoped =>
        builder.Entity<TEntity>().HasQueryFilter(TenantFilter, e => e.TenantId == TenantId);

    private void StampChanges()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantScoped>())
        {
            if (entry is { State: EntityState.Added, Entity.TenantId: 0 })
            {
                entry.Property(e => e.TenantId).CurrentValue = TenantId;
            }

            if (entry.State != EntityState.Unchanged && entry.Entity.TenantId != TenantId)
            {
                throw new InvalidOperationException("Başka bir firmanın kaydı bu firmanın veritabanına yazılamaz.");
            }
        }
    }
}
