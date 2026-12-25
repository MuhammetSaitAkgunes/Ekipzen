using Ekipzen.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Personnel;

internal sealed class NationalIdKeyConfiguration : IEntityTypeConfiguration<NationalIdKey>
{
    public void Configure(EntityTypeBuilder<NationalIdKey> key)
    {
        key.ToTable("NationalIdKeys");
        key.Property(k => k.ProtectedKey).HasMaxLength(512);
        key.HasIndex(k => k.TenantId).IsUnique();
    }
}
