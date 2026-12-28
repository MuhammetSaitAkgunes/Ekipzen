using Ekipzen.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Documents;

internal sealed class DocumentOpeningConfiguration : IEntityTypeConfiguration<DocumentOpening>
{
    public void Configure(EntityTypeBuilder<DocumentOpening> opening)
    {
        opening.ToTable("DocumentOpenings", table =>
        {
            table.HasCheckConstraint(
                "CK_DocumentOpenings_File",
                "([DocumentId] IS NOT NULL AND [SubmissionId] IS NULL) OR ([DocumentId] IS NULL AND [SubmissionId] IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_DocumentOpenings_Name",
                "([OpenedByRole] = N'Employee' AND [OpenedByName] IS NULL)"
                + " OR ([OpenedByRole] <> N'Employee' AND [OpenedByName] IS NOT NULL)");

            // Değiştirmeyi ve silmeyi durdurur. EF tetikleyiciyi kendisi kurmaz, migration'daki SQL kurar.
            table.HasTrigger("TR_DocumentOpenings_Immutable");
        });

        opening.Property(o => o.OpenedByUserId).HasMaxLength(450);
        opening.Property(o => o.OpenedByRole).HasConversion<string>().HasMaxLength(32);
        opening.Property(o => o.OpenedByEmail).HasMaxLength(256);
        opening.Property(o => o.OpenedByName).HasMaxLength(128);

        opening.HasOne(o => o.Employee).WithMany().HasForeignKey(o => o.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        opening.HasOne(o => o.Document).WithMany().HasForeignKey(o => o.DocumentId).OnDelete(DeleteBehavior.Restrict);
        opening.HasOne(o => o.Submission).WithMany().HasForeignKey(o => o.SubmissionId).OnDelete(DeleteBehavior.Restrict);

        // Liste en yeniden eskiye numarayla sıralanır; firmanın tamamında birincil anahtar, tek kişide bu dizin yeter.
        // Sayım da satırlara gitmeden yalnız bu dizinden yapılır.
        opening.HasIndex(o => new { o.EmployeeId, o.TenantId });
    }
}
