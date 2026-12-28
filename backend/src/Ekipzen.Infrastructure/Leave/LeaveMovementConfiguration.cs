using Ekipzen.Domain.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Leave;

internal sealed class LeaveMovementConfiguration : IEntityTypeConfiguration<LeaveMovement>
{
    public void Configure(EntityTypeBuilder<LeaveMovement> movement)
    {
        movement.ToTable("LeaveMovements", table => table.HasCheckConstraint(
            "CK_LeaveMovements_Kind",
            "([Kind] = N'Opening' AND [LeaveRequestId] IS NULL AND [CreationRequestId] IS NOT NULL)"
            + " OR ([Kind] = N'Adjustment' AND [LeaveRequestId] IS NULL AND [CreationRequestId] IS NOT NULL AND [Days] <> 0)"
            + " OR ([Kind] = N'Usage' AND [LeaveRequestId] IS NOT NULL AND [CreationRequestId] IS NULL AND [Days] < 0)"
            + " OR ([Kind] = N'UsageReversal' AND [LeaveRequestId] IS NOT NULL AND [CreationRequestId] IS NULL AND [Days] > 0)"));

        movement.Property(m => m.Kind).HasConversion<string>().HasMaxLength(32);
        movement.Property(m => m.Days).HasPrecision(6, 1);
        movement.Property(m => m.CreatedByUserId).HasMaxLength(450);

        movement.HasOne(m => m.Employee).WithMany().HasForeignKey(m => m.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        movement.HasOne<LeaveRequest>().WithMany().HasForeignKey(m => m.LeaveRequestId).OnDelete(DeleteBehavior.Restrict);

        movement.HasIndex(m => new { m.EmployeeId, m.Date });
        movement.HasIndex(m => new { m.LeaveRequestId, m.Kind }).IsUnique().HasFilter("[LeaveRequestId] IS NOT NULL");
        movement.HasIndex(m => new { m.TenantId, m.CreationRequestId }).IsUnique().HasFilter("[CreationRequestId] IS NOT NULL");
    }
}
