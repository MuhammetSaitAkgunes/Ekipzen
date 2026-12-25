using System.Reflection;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Tenancy;

/// <summary>
/// Tek bir firmanın veritabanı. Hesap tutmaz. Firma zaten kendi veritabanıyla ayrılır;
/// <c>TenantId</c> süzgeci, bağlantı yanlış veritabanına giderse veriyi göstermeyen ikinci korumadır.
/// </summary>
public sealed class TenantDbContext(DbContextOptions<TenantDbContext> options, ICurrentTenant tenant)
    : DbContext(options)
{
    private static readonly MethodInfo AddFilterMethod =
        typeof(TenantDbContext).GetMethod(nameof(AddFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private int TenantId => tenant.Id;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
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
        builder.Entity<TEntity>().HasQueryFilter(e => e.TenantId == TenantId);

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
