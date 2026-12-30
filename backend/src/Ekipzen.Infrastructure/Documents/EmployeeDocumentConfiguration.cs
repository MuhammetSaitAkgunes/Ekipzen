using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Retention;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Documents;

internal sealed class EmployeeDocumentConfiguration : IEntityTypeConfiguration<EmployeeDocument>
{
    /// <summary>200 karakterin şifreli hali en çok yaklaşık 950 karakterdir; pay bırakıldı.</summary>
    private const int ProtectedLength = 1500;

    public void Configure(EntityTypeBuilder<EmployeeDocument> document)
    {
        document.ToTable("EmployeeDocuments", table =>
        {
            table.HasCheckConstraint(
                "CK_EmployeeDocuments_Withdrawal",
                "([WithdrawnAtUtc] IS NULL AND [WithdrawnByUserId] IS NULL AND [WithdrawalReasonProtected] IS NULL)"
                + " OR ([WithdrawnAtUtc] IS NOT NULL AND [WithdrawnByUserId] IS NOT NULL AND [WithdrawalReasonProtected] IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_EmployeeDocuments_Erased",
                "[ErasedAtUtc] IS NULL OR ([FileNameProtected] = N'' AND [DescriptionProtected] IS NULL AND [ExpiresOn] IS NULL"
                + " AND ISNULL([WithdrawalReasonProtected], N'') = N'')");
        });
        document.HasQueryFilter(ErasedDocuments.Filter, d => d.ErasedAtUtc == null);

        document.Property(d => d.TypeCode).HasMaxLength(64);
        document.Property(d => d.DescriptionProtected).HasMaxLength(ProtectedLength);
        document.Property(d => d.FileNameProtected).HasMaxLength(ProtectedLength);
        document.Property(d => d.CreatedByUserId).HasMaxLength(450);
        document.Property(d => d.UpdatedByUserId).HasMaxLength(450);
        document.Property(d => d.WithdrawnByUserId).HasMaxLength(450);
        document.Property(d => d.WithdrawalReasonProtected).HasMaxLength(ProtectedLength);
        document.Property(d => d.Version).IsRowVersion();

        document.HasOne<Employee>().WithMany().HasForeignKey(d => d.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        document.HasIndex(d => new { d.TenantId, d.UploadRequestId }).IsUnique();
    }
}
