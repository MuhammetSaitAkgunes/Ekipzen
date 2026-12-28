using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Closing;

internal sealed class MonthClosingConfiguration : IEntityTypeConfiguration<MonthClosing>
{
    private const string InForce = "[ReopenedAtUtc] IS NULL";

    public void Configure(EntityTypeBuilder<MonthClosing> closing)
    {
        closing.ToTable("MonthClosings", table =>
        {
            table.HasCheckConstraint("CK_MonthClosings_Month", "DAY([Month]) = 1");
            table.HasCheckConstraint(
                "CK_MonthClosings_Reopened",
                $"({InForce} AND [ReopenedByUserId] IS NULL AND [ReopenedByName] IS NULL AND [ReopenedByRole] IS NULL AND [ReopenReasonProtected] IS NULL)"
                + " OR ([ReopenedAtUtc] IS NOT NULL AND [ReopenedByUserId] IS NOT NULL AND [ReopenedByName] IS NOT NULL"
                + " AND [ReopenedByRole] IS NOT NULL AND [ReopenReasonProtected] IS NOT NULL)");

            // Silmeyi ve yeniden açılmış kapanışın değişmesini durdurur. EF kendisi kurmaz, migration'daki SQL kurar.
            table.HasTrigger("TR_MonthClosings_Keep");
        });

        // Veritabanı saatin UTC olduğunu tutmaz; işaretsiz dönen saat ekranda üç saat geri görünürdü.
        closing.Property(c => c.ClosedAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time, DateTimeKind.Utc));
        closing.Property(c => c.ReopenedAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time!.Value, DateTimeKind.Utc));
        closing.Property(c => c.ClosedByUserId).HasMaxLength(450);
        closing.Property(c => c.ClosedByName).HasMaxLength(128);
        closing.Property(c => c.ReopenedByUserId).HasMaxLength(450);
        closing.Property(c => c.ReopenedByName).HasMaxLength(128);
        closing.Property(c => c.ReopenedByRole).HasConversion<string>().HasMaxLength(32);
        closing.Ignore(c => c.IsInForce);
        closing.HasMany(c => c.People).WithOne().HasForeignKey(p => p.MonthClosingId).OnDelete(DeleteBehavior.Restrict);

        // Bir ayın yürürlükte tek kapanışı olur; geri açılanlar geçmiş olarak kalır.
        closing.HasIndex(c => new { c.TenantId, c.Month }).IsUnique().HasFilter(InForce);
        closing.HasIndex(c => new { c.TenantId, c.CreationRequestId }).IsUnique();
    }
}

internal sealed class ClosedEmployeeConfiguration : IEntityTypeConfiguration<ClosedEmployee>
{
    public void Configure(EntityTypeBuilder<ClosedEmployee> person)
    {
        person.ToTable("ClosedEmployees", table => table.HasTrigger("TR_ClosedEmployees_Immutable"));
        person.HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        person.HasIndex(p => new { p.MonthClosingId, p.EmployeeId }).IsUnique();
    }
}
