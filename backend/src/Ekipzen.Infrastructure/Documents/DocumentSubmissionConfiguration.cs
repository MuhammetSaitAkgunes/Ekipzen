using Ekipzen.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Documents;

internal sealed class DocumentSubmissionConfiguration : IEntityTypeConfiguration<DocumentSubmission>
{
    /// <summary>200 karakterin şifreli hali en çok yaklaşık 950 karakterdir; pay bırakıldı.</summary>
    private const int ProtectedLength = 1500;

    public void Configure(EntityTypeBuilder<DocumentSubmission> submission)
    {
        submission.ToTable("DocumentSubmissions", table => table.HasCheckConstraint(
            "CK_DocumentSubmissions_Status",
            "([Status] = N'Pending' AND [ClosedAtUtc] IS NULL AND [DocumentId] IS NULL)"
            + " OR ([Status] = N'Accepted' AND [ClosedAtUtc] IS NOT NULL AND [DocumentId] IS NOT NULL)"
            + " OR ([Status] = N'Rejected' AND [ClosedAtUtc] IS NOT NULL AND [DocumentId] IS NULL AND [MessageToEmployeeProtected] IS NOT NULL)"
            + " OR ([Status] = N'TakenBack' AND [ClosedAtUtc] IS NOT NULL AND [DocumentId] IS NULL)"));

        submission.Property(s => s.TypeCode).HasMaxLength(64);
        submission.Property(s => s.DescriptionProtected).HasMaxLength(ProtectedLength);
        submission.Property(s => s.FileNameProtected).HasMaxLength(ProtectedLength);
        submission.Property(s => s.MessageToEmployeeProtected).HasMaxLength(ProtectedLength);
        submission.Property(s => s.CreatedByUserId).HasMaxLength(450);
        submission.Property(s => s.ClosedByUserId).HasMaxLength(450);
        submission.Property(s => s.Status).HasConversion<string>().HasMaxLength(32);

        submission.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        submission.HasOne(s => s.Document).WithMany().HasForeignKey(s => s.DocumentId).OnDelete(DeleteBehavior.Restrict);
        submission.HasIndex(s => new { s.TenantId, s.UploadRequestId }).IsUnique();
        submission.HasIndex(s => s.Status);
    }
}
