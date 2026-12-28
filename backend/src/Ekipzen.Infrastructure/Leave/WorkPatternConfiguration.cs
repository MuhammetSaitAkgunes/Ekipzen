using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Leave;

internal sealed class WorkPatternConfiguration : IEntityTypeConfiguration<WorkPattern>
{
    public void Configure(EntityTypeBuilder<WorkPattern> pattern)
    {
        pattern.ToTable("WorkPatterns");
        pattern.Property(p => p.CreatedByUserId).HasMaxLength(450);
        pattern.Property(p => p.UpdatedByUserId).HasMaxLength(450);
        pattern.Property(p => p.Version).IsRowVersion();
        pattern.HasMany(p => p.Days).WithOne().HasForeignKey(d => d.WorkPatternId).OnDelete(DeleteBehavior.Cascade);
        pattern.HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        // Süzgeç kaldırılır: EF boş değerleri dışarıda bırakırdı, oysa firmanın düzeni de her tarihte tektir.
        pattern.HasIndex(p => new { p.TenantId, p.EmployeeId, p.EffectiveFrom }).IsUnique().HasFilter(null);
    }
}

internal sealed class WorkPatternDayConfiguration : IEntityTypeConfiguration<WorkPatternDay>
{
    public void Configure(EntityTypeBuilder<WorkPatternDay> day)
    {
        day.ToTable("WorkPatternDays", table => table.HasCheckConstraint(
            "CK_WorkPatternDays_Minutes",
            "([Kind] = N'Work' AND [Minutes] > 0) OR ([Kind] <> N'Work' AND [Minutes] = 0)"));
        day.HasKey(d => new { d.WorkPatternId, d.Day });
        day.Property(d => d.Day).HasConversion<string>().HasMaxLength(16);
        day.Property(d => d.Kind).HasConversion<string>().HasMaxLength(32);
    }
}
