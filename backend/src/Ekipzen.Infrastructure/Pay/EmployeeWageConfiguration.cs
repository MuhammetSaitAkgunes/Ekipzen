using Ekipzen.Domain.Payroll.WorkPay;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Pay;

internal sealed class EmployeeWageConfiguration : IEntityTypeConfiguration<EmployeeWage>
{
    public void Configure(EntityTypeBuilder<EmployeeWage> wage)
    {
        wage.ToTable("EmployeeWages");
        wage.Property(w => w.Basis).HasConversion<string>().HasMaxLength(32);
        wage.Property(w => w.CreatedByUserId).HasMaxLength(450);
        wage.Property(w => w.UpdatedByUserId).HasMaxLength(450);
        wage.Property(w => w.Version).IsRowVersion();
        wage.HasOne(w => w.Employee).WithMany().HasForeignKey(w => w.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        wage.HasIndex(w => new { w.EmployeeId, w.EffectiveFrom }).IsUnique();
    }
}
