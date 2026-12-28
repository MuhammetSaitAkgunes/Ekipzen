using Ekipzen.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Personnel;

/// <remarks>Dönemlerin kesişmediğini veritabanı değil <see cref="EmployeeStore"/> denetler; satırlar arası kural kısıtla yazılamaz.</remarks>
internal sealed class PastEmploymentConfiguration : IEntityTypeConfiguration<PastEmployment>
{
    public void Configure(EntityTypeBuilder<PastEmployment> employment)
    {
        employment.ToTable("PastEmployments", table => table.HasCheckConstraint(
            "CK_PastEmployments_TerminationDate", "[TerminationDate] >= [HireDate]"));

        // Uzunluklar EmployeeConfiguration ile aynıdır: değerler oradan kopyalanır.
        employment.Property(e => e.TerminationReasonProtected).HasMaxLength(EmployeeConfiguration.ProtectedLength);
        employment.Property(e => e.JobTitle).HasMaxLength(150);
        employment.Property(e => e.Department).HasMaxLength(150);
        employment.Property(e => e.OccupationCode).HasMaxLength(7);
        employment.Property(e => e.ContractType).HasConversion<string>().HasMaxLength(32);
        employment.Property(e => e.WorkType).HasConversion<string>().HasMaxLength(32);
        employment.Property(e => e.CreatedByUserId).HasMaxLength(450);

        employment.HasOne<Employee>().WithMany(e => e.PastEmployments)
            .HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        employment.HasIndex(e => new { e.TenantId, e.RehireRequestId }).IsUnique();
    }
}
