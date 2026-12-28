using Ekipzen.Domain.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Leave;

internal sealed class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> request)
    {
        request.ToTable("LeaveRequests", table =>
        {
            table.HasCheckConstraint("CK_LeaveRequests_Dates", "[EndDate] >= [StartDate]");
            table.HasCheckConstraint(
                "CK_LeaveRequests_Status",
                "([Status] = N'Pending' AND [DecidedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [Days] IS NULL)"
                + " OR ([Status] = N'Approved' AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL AND [Days] > 0)"
                + " OR ([Status] = N'Rejected' AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL AND [Days] IS NULL)"
                + " OR ([Status] = N'Cancelled' AND [CancelledAtUtc] IS NOT NULL)");
        });

        request.Property(r => r.Days).HasPrecision(6, 1);
        request.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
        request.Property(r => r.CreatedByUserId).HasMaxLength(450);
        request.Property(r => r.DecidedByUserId).HasMaxLength(450);
        request.Property(r => r.CancelledByUserId).HasMaxLength(450);
        request.Property(r => r.Version).IsRowVersion();

        request.HasOne(r => r.Employee).WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        request.HasIndex(r => new { r.TenantId, r.CreationRequestId }).IsUnique();
        request.HasIndex(r => new { r.EmployeeId, r.StartDate });
        request.HasIndex(r => new { r.Status, r.StartDate });
    }
}
