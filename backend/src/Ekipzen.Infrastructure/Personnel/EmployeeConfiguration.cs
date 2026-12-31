using Ekipzen.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Personnel;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    /// <summary>Şifreli metin aslından uzundur ve uzunluğu Data Protection'ın biçimine bağlıdır; pay bırakıldı.</summary>
    internal const int ProtectedLength = 512;

    public void Configure(EntityTypeBuilder<Employee> employee)
    {
        employee.ToTable("Employees", table =>
        {
            table.HasCheckConstraint(
                "CK_Employees_TerminationDate", "[TerminationDate] IS NULL OR [TerminationDate] >= [HireDate]");
            table.HasCheckConstraint(
                "CK_Employees_TerminationReason", "[TerminationReasonProtected] IS NULL OR [TerminationDate] IS NOT NULL");
        });

        employee.Property(e => e.FirstName).HasMaxLength(100);
        employee.Property(e => e.LastName).HasMaxLength(100);
        employee.Property(e => e.NationalIdProtected).HasMaxLength(ProtectedLength);
        employee.Property(e => e.NationalIdHash).HasColumnType("binary(32)");
        employee.Property(e => e.Gender).HasConversion<string>().HasMaxLength(16);
        employee.Property(e => e.EducationLevel).HasConversion<string>().HasMaxLength(32);
        employee.Property(e => e.Phone).HasMaxLength(32);
        employee.Property(e => e.Email).HasMaxLength(256);
        employee.Property(e => e.Address).HasMaxLength(500);
        employee.Property(e => e.EmergencyContactName).HasMaxLength(200);
        employee.Property(e => e.EmergencyContactPhone).HasMaxLength(32);
        employee.Property(e => e.TerminationReasonProtected).HasMaxLength(ProtectedLength);
        employee.Property(e => e.JobTitle).HasMaxLength(150);
        employee.Property(e => e.Department).HasMaxLength(150);
        employee.Property(e => e.OccupationCode).HasMaxLength(7);
        employee.Property(e => e.ContractType).HasConversion<string>().HasMaxLength(32);
        employee.Property(e => e.WorkType).HasConversion<string>().HasMaxLength(32);
        employee.Property(e => e.IbanProtected).HasMaxLength(ProtectedLength);
        employee.Property(e => e.BankName).HasMaxLength(100);
        employee.Property(e => e.BankBranch).HasMaxLength(100);
        employee.Property(e => e.BankAccountNumberProtected).HasMaxLength(ProtectedLength);
        employee.Property(e => e.InsuranceNumberProtected).HasMaxLength(ProtectedLength);
        employee.Property(e => e.CreatedByUserId).HasMaxLength(450);
        employee.Property(e => e.UpdatedByUserId).HasMaxLength(450);
        employee.Property(e => e.Version).IsRowVersion();

        employee.HasIndex(e => new { e.TenantId, e.NationalIdHash })
            .IsUnique().HasFilter("[NationalIdHash] IS NOT NULL");
        employee.HasIndex(e => new { e.TenantId, e.CreationRequestId }).IsUnique();
    }
}
