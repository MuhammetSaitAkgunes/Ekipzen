using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Garnishments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Garnishments;

/// <remarks>
/// Dosya numarasında benzersiz indeks yoktur: SQL Server o hatanın metnine, dolayısıyla günlüğe satırdaki
/// değeri yazar. Aynı dosyanın iki kez girilmesini <see cref="GarnishmentStore"/> kilit altında denetler.
/// </remarks>
internal sealed class GarnishmentConfiguration : IEntityTypeConfiguration<Garnishment>
{
    public void Configure(EntityTypeBuilder<Garnishment> garnishment)
    {
        garnishment.ToTable("Garnishments", table =>
        {
            table.HasCheckConstraint(
                "CK_Garnishments_Closed",
                "([Status] = N'Closed' AND [ClosedOn] IS NOT NULL AND [SortOrder] IS NULL)"
                + " OR ([Status] <> N'Closed' AND [ClosedOn] IS NULL AND [SortOrder] IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_Garnishments_Rate",
                "([RateNumerator] IS NULL AND [RateDenominator] IS NULL AND [MonthlyAmount] IS NOT NULL)"
                + " OR ([RateNumerator] > 0 AND [RateDenominator] IS NOT NULL AND [RateDenominator] >= [RateNumerator])");
        });

        garnishment.Property(g => g.Office).HasMaxLength(200);
        garnishment.Property(g => g.FileNumber).HasMaxLength(50);
        garnishment.Property(g => g.Creditor).HasMaxLength(200);
        garnishment.Property(g => g.DeductionType).HasConversion<string>().HasMaxLength(32);
        garnishment.Property(g => g.DebtAmount).HasPrecision(18, 2);
        garnishment.Property(g => g.MonthlyAmount).HasPrecision(18, 2);
        garnishment.Property(g => g.Status).HasConversion<string>().HasMaxLength(32);
        garnishment.Property(g => g.CreatedByUserId).HasMaxLength(450);
        garnishment.Property(g => g.UpdatedByUserId).HasMaxLength(450);
        garnishment.Property(g => g.Version).IsRowVersion();

        garnishment.HasOne(g => g.Employee).WithMany().HasForeignKey(g => g.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        garnishment.HasOne<EmployeeDocument>().WithMany().HasForeignKey(g => g.DocumentId).OnDelete(DeleteBehavior.Restrict);

        garnishment.HasIndex(g => new { g.TenantId, g.CreationRequestId }).IsUnique();
        garnishment.HasIndex(g => new { g.EmployeeId, g.SortOrder })
            .IsUnique().HasFilter("[SortOrder] IS NOT NULL");
    }
}
