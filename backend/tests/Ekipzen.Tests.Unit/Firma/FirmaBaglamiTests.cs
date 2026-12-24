using Ekipzen.Infrastructure.Tenancy;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ekipzen.Tests.Unit.Firma;

public sealed class FirmaBaglamiTests
{
    [Fact]
    public void SecilenFirma_AyniKapsamdaDegismez()
    {
        var firma = new CurrentTenant();
        firma.Select(1, "Database=A");

        var degistir = () => firma.Select(2, "Database=B");

        degistir.Should().Throw<InvalidOperationException>();
        firma.Id.Should().Be(1);
        firma.ConnectionString.Should().Be("Database=A");
    }

    [Fact]
    public void Model_MigrationlaAynidir()
    {
        using var baglam = new TenantDbContextFactory().CreateDbContext([]);

        baglam.Database.HasPendingModelChanges().Should().BeFalse("model değişince migration da yazılmalı");
    }

    [Fact]
    public void TenantIdTasimayanTablo_FirmaVeritabaninaGiremez()
    {
        var secenekler = new DbContextOptionsBuilder<TenantDbContext>()
            .UseSqlServer("Server=yok")
            .ReplaceService<IModelCustomizer, SahipsizTabloEkleyen>();
        using var baglam = new TenantDbContext(secenekler.Options, new CurrentTenant());

        var kur = () => baglam.Model;

        kur.Should().Throw<InvalidOperationException>().WithMessage($"*{nameof(SahipsizKayit)}*");
    }

    private sealed class SahipsizKayit
    {
        public int Id { get; init; }
    }

    private sealed class SahipsizTabloEkleyen(ModelCustomizerDependencies bagimliliklar)
        : ModelCustomizer(bagimliliklar)
    {
        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            modelBuilder.Entity<SahipsizKayit>();
            base.Customize(modelBuilder, context);
        }
    }
}
