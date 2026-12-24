using System.Linq.Expressions;
using System.Reflection;
using Ekipzen.Domain.Common;
using Ekipzen.Infrastructure.Tenancy;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Ekipzen.Tests.Unit.Firma;

/// <summary>
/// Firma veritabanının her tablosu <c>TenantId</c> taşır ve her sorgu onunla süzülür. Yeni tablo için
/// buraya bir şey eklenmez: denetim modeli dolaşır.
/// </summary>
public sealed class FirmaSuzgeciTests
{
    private const int Firma = 7;

    private static readonly MethodInfo SorguYontemi =
        typeof(FirmaSuzgeciTests).GetMethod(nameof(Sorgu), BindingFlags.Static | BindingFlags.NonPublic)!;

    [Fact]
    public void UretimModelindekiHerTablo_FirmaylaSuzulur()
    {
        using var baglam = Baglam();

        Korunmayanlar(baglam).Should().BeEmpty();
    }

    /// <summary>Yukarıdaki denetim, süzgeçsiz kalan tabloyu gerçekten yakalar; model boşken de sessiz kalmaz.</summary>
    [Fact]
    public void Denetim_YalnizKorunmayanlariBulur()
    {
        using var baglam = Baglam(s => s.ReplaceService<IModelCustomizer, OrnekModel>());

        Korunmayanlar(baglam).Should().BeEquivalentTo(
            "tablo OrnekSatirlari: TenantId yok",
            $"{nameof(SuzgeciKaldirilan)}: süzgeç yok");
    }

    private static TenantDbContext Baglam(Action<DbContextOptionsBuilder>? ayarla = null)
    {
        var secenekler = new DbContextOptionsBuilder<TenantDbContext>();
        secenekler.UseTenantDatabase("Server=yok");
        ayarla?.Invoke(secenekler);
        var firma = new CurrentTenant();
        firma.Select(Firma, "Server=yok");
        return new TenantDbContext(secenekler.Options, firma);
    }

    private static IEnumerable<string> Korunmayanlar(TenantDbContext baglam) =>
        baglam.Model.GetRelationalModel().Tables
            .Where(tablo => tablo.FindColumn(nameof(ITenantScoped.TenantId)) is null)
            .Select(tablo => $"tablo {tablo.Name}: TenantId yok")
            .Concat(baglam.Model.GetEntityTypes()
                .Where(tip => !tip.IsOwned() && !Suzulur(baglam, tip))
                .Select(tip => $"{tip.ClrType.Name}: süzgeç yok"));

    /// <summary>Süzgecin varlığına değil, sunucuya gidecek SQL'e bakar: koşul bu firmanın numarasıyla kurulmalı.</summary>
    private static bool Suzulur(TenantDbContext baglam, IEntityType tip)
    {
        var sql = (string)SorguYontemi.MakeGenericMethod(tip.ClrType).Invoke(null, [baglam])!;
        return sql.Contains("[TenantId] = @", StringComparison.Ordinal)
            && sql.Contains($" int = {Firma};", StringComparison.Ordinal);
    }

    private static string Sorgu<TKayit>(TenantDbContext baglam)
        where TKayit : class =>
        baglam.Set<TKayit>().ToQueryString();

    private class OrnekKayit : ITenantScoped
    {
        public int Id { get; init; }

        public int TenantId { get; init; }

        public List<OrnekSatir> Satirlar { get; init; } = [];
    }

    private sealed class TureyenKayit : OrnekKayit;

    private sealed class OrnekSatir
    {
        public int Id { get; init; }
    }

    private sealed class SuzgeciKaldirilan : ITenantScoped
    {
        public int Id { get; init; }

        public int TenantId { get; init; }
    }

    private sealed class OrnekModel(ModelCustomizerDependencies bagimliliklar) : ModelCustomizer(bagimliliklar)
    {
        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            modelBuilder.Entity<OrnekKayit>().OwnsMany(k => k.Satirlar, s => s.ToTable("OrnekSatirlari"));
            modelBuilder.Entity<TureyenKayit>();
            modelBuilder.Entity<SuzgeciKaldirilan>();
            base.Customize(modelBuilder, context);
            modelBuilder.Entity<SuzgeciKaldirilan>().HasQueryFilter((LambdaExpression?)null);
        }
    }
}
