using Ekipzen.Domain.Timesheets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Timesheets;

internal sealed class TimesheetEntryConfiguration : IEntityTypeConfiguration<TimesheetEntry>
{
    public void Configure(EntityTypeBuilder<TimesheetEntry> entry)
    {
        entry.ToTable("TimesheetEntries", table =>
        {
            table.HasCheckConstraint("CK_TimesheetEntries_Dates", "[EndDate] >= [StartDate]");
            table.HasCheckConstraint(
                "CK_TimesheetEntries_Kind",
                "([Kind] = N'Absence' AND [ReasonProtected] IS NOT NULL AND [Minutes] IS NULL AND [MealDays] IS NULL)"
                + " OR ([Kind] IN (N'Overtime', N'ExtraHours', N'RestDayWork', N'HolidayWork') AND [StartDate] = [EndDate]"
                + " AND [Minutes] IS NOT NULL AND [Minutes] > 0 AND [ReasonProtected] IS NULL AND [MealDays] IS NULL)"
                + " OR ([Kind] = N'MealDays' AND [MealDays] IS NOT NULL AND [MealDays] >= 0 AND [ReasonProtected] IS NULL AND [Minutes] IS NULL)");
        });

        entry.Property(e => e.Kind).HasConversion<string>().HasMaxLength(32);
        entry.Property(e => e.CreatedByUserId).HasMaxLength(450);
        entry.Property(e => e.WithdrawnByUserId).HasMaxLength(450);
        entry.Property(e => e.Version).IsRowVersion();

        entry.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<TimesheetEntry>().WithMany().HasForeignKey(e => e.ReplacesId).OnDelete(DeleteBehavior.Restrict);

        entry.HasIndex(e => new { e.TenantId, e.CreationRequestId }).IsUnique();
        entry.HasIndex(e => new { e.EmployeeId, e.StartDate });
        entry.HasIndex(e => e.StartDate);
    }
}
