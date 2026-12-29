using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Payroll;

internal sealed class ApprovedPayrollConfiguration : IEntityTypeConfiguration<ApprovedPayroll>
{
    private const string NotWithdrawn = "[WithdrawnAtUtc] IS NULL";

    public void Configure(EntityTypeBuilder<ApprovedPayroll> payroll)
    {
        payroll.ToTable("ApprovedPayrolls", table =>
        {
            table.HasCheckConstraint("CK_ApprovedPayrolls_Month", "DAY([Month]) = 1");
            table.HasCheckConstraint(
                "CK_ApprovedPayrolls_Withdrawn",
                $"({NotWithdrawn} AND [WithdrawnByUserId] IS NULL AND [WithdrawnByName] IS NULL AND [WithdrawReasonProtected] IS NULL)"
                + " OR ([WithdrawnAtUtc] IS NOT NULL AND [WithdrawnByUserId] IS NOT NULL AND [WithdrawnByName] IS NOT NULL"
                + " AND [WithdrawReasonProtected] IS NOT NULL)");

            // Silmeyi ve geri alınmış onayın değişmesini durdurur. EF kendisi kurmaz, migration'daki SQL kurar.
            table.HasTrigger("TR_ApprovedPayrolls_Keep");
        });
        // Veritabanı saatin UTC olduğunu tutmaz.
        payroll.Property(p => p.ApprovedAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time, DateTimeKind.Utc));
        payroll.Property(p => p.WithdrawnAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time!.Value, DateTimeKind.Utc));
        payroll.Property(p => p.ApprovedByUserId).HasMaxLength(450);
        payroll.Property(p => p.ApprovedByName).HasMaxLength(128);
        payroll.Property(p => p.WithdrawnByUserId).HasMaxLength(450);
        payroll.Property(p => p.WithdrawnByName).HasMaxLength(128);
        payroll.HasOne(p => p.Closing).WithMany().HasForeignKey(p => p.MonthClosingId).OnDelete(DeleteBehavior.Restrict);
        payroll.HasMany(p => p.Payslips).WithOne(s => s.Payroll).HasForeignKey(s => s.ApprovedPayrollId).OnDelete(DeleteBehavior.Restrict);

        // Bir kapanışın yürürlükte tek onayı olur; geri alınanlar geçmiş olarak kalır.
        payroll.HasIndex(p => p.MonthClosingId).IsUnique().HasFilter(NotWithdrawn);
        payroll.HasIndex(p => new { p.TenantId, p.CreationRequestId }).IsUnique();
        payroll.HasIndex(p => p.Month);
    }
}

internal sealed class ApprovedPayslipConfiguration : IEntityTypeConfiguration<ApprovedPayslip>
{
    public void Configure(EntityTypeBuilder<ApprovedPayslip> payslip)
    {
        payslip.ToTable("ApprovedPayslips", table => table.HasTrigger("TR_ApprovedPayslips_Immutable"));
        payslip.HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        payslip.HasIndex(p => new { p.ApprovedPayrollId, p.EmployeeId, p.HiredOn }).IsUnique();
    }
}

internal sealed class MonthlyPayRecordConfiguration : IEntityTypeConfiguration<MonthlyPayRecord>
{
    public void Configure(EntityTypeBuilder<MonthlyPayRecord> record)
    {
        record.ToTable("MonthlyPayRecords", table => table.HasCheckConstraint("CK_MonthlyPayRecords_Month", "DAY([Month]) = 1"));
        record.Property(r => r.Kind).HasConversion<string>().HasMaxLength(32);
        record.Property(r => r.UpdatedByUserId).HasMaxLength(450);
        record.Property(r => r.Version).IsRowVersion();
        record.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        record.HasIndex(r => new { r.EmployeeId, r.Month, r.Kind }).IsUnique();
        record.HasIndex(r => r.Month);
    }
}

internal sealed class PayrollSettingsConfiguration : IEntityTypeConfiguration<PayrollSettings>
{
    public void Configure(EntityTypeBuilder<PayrollSettings> settings)
    {
        settings.ToTable("PayrollSettings", table =>
        {
            table.HasCheckConstraint("CK_PayrollSettings_Month", "DAY([EffectiveFrom]) = 1");
            table.HasCheckConstraint("CK_PayrollSettings_Meal", "[MealPayment] IN (N'Cash', N'Card')");
        });
        settings.Property(s => s.MealPayment).HasConversion<string>().HasMaxLength(32);
        settings.Property(s => s.EmployerDiscount).HasConversion<string>().HasMaxLength(32);
        settings.Property(s => s.UpdatedByUserId).HasMaxLength(450);
        settings.Property(s => s.Version).IsRowVersion();
        settings.HasIndex(s => new { s.TenantId, s.EffectiveFrom }).IsUnique();
    }
}
