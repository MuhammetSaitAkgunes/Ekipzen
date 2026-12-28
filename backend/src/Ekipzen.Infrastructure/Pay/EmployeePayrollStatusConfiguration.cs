using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Pay;

internal sealed class EmployeePayrollStatusConfiguration : IEntityTypeConfiguration<EmployeePayrollStatus>
{
    public void Configure(EntityTypeBuilder<EmployeePayrollStatus> status)
    {
        status.ToTable("EmployeePayrollStatuses", table =>
            table.HasCheckConstraint("CK_EmployeePayrollStatuses_Month", "DAY([EffectiveFrom]) = 1"));
        status.Property(s => s.Insurance).HasConversion<string>().HasMaxLength(32);
        status.Property(s => s.IncentiveProtected).HasMaxLength(EmployeeConfiguration.ProtectedLength);
        status.Property(s => s.DisabilityProtected).HasMaxLength(EmployeeConfiguration.ProtectedLength);
        status.Property(s => s.CreatedByUserId).HasMaxLength(450);
        status.Property(s => s.UpdatedByUserId).HasMaxLength(450);
        status.Property(s => s.Version).IsRowVersion();
        status.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        status.HasIndex(s => new { s.EmployeeId, s.EffectiveFrom }).IsUnique();
    }
}
