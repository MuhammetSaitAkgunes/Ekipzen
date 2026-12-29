using Ekipzen.Domain.Reminders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Reminders;

internal sealed class CompanyReminderConfiguration : IEntityTypeConfiguration<CompanyReminder>
{
    public void Configure(EntityTypeBuilder<CompanyReminder> reminder)
    {
        reminder.ToTable("CompanyReminders", table => table.HasCheckConstraint(
            "CK_CompanyReminders_Emails",
            "[EmailsSent] >= 0 AND [EmailsFailed] >= 0 AND [EmailsSent] + [EmailsFailed] <= [Recipients]"));

        // Veritabanı saatin UTC olduğunu tutmaz; işaretsiz dönen saat ekranda üç saat geri görünürdü.
        reminder.Property(r => r.RemindedAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time, DateTimeKind.Utc));
        reminder.Property(r => r.RemindedByUserId).HasMaxLength(450);
        reminder.Property(r => r.RemindedByName).HasMaxLength(128);
        reminder.HasIndex(r => new { r.TenantId, r.Number }).IsUnique();
        reminder.HasIndex(r => new { r.TenantId, r.CreationRequestId }).IsUnique();
    }
}

internal sealed class CompanyContactConfiguration : IEntityTypeConfiguration<CompanyContact>
{
    public void Configure(EntityTypeBuilder<CompanyContact> contact)
    {
        contact.ToTable("CompanyContacts");
        contact.Property(c => c.WhatsAppNumber).HasMaxLength(WhatsAppNumber.MaximumLength);
        contact.Property(c => c.UpdatedByUserId).HasMaxLength(450);
        contact.Property(c => c.Version).IsRowVersion();
        contact.HasIndex(c => c.TenantId).IsUnique();
    }
}
