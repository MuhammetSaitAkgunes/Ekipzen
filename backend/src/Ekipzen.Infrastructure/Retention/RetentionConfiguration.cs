using Ekipzen.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.Retention;

internal sealed class RetentionSettingConfiguration : IEntityTypeConfiguration<RetentionSetting>
{
    public void Configure(EntityTypeBuilder<RetentionSetting> setting)
    {
        setting.ToTable("RetentionSettings", table => table.HasCheckConstraint(
            "CK_RetentionSettings_Years", $"[Years] BETWEEN {RetentionSetting.MinYears} AND {RetentionSetting.MaxYears}"));
        setting.Property(s => s.SetAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time, DateTimeKind.Utc));
        setting.Property(s => s.SetByUserId).HasMaxLength(450);
        setting.Property(s => s.SetByName).HasMaxLength(128);

        // Süzgeçsizdir: boş değer de bir kez geçer. Aynı seçimi değiştiren iki istekten ikincisi buna takılır.
        setting.HasIndex(s => new { s.TenantId, s.PreviousId }).IsUnique().HasFilter(null);
    }
}

internal sealed class DocumentErasureConfiguration : IEntityTypeConfiguration<DocumentErasure>
{
    public void Configure(EntityTypeBuilder<DocumentErasure> erasure)
    {
        erasure.ToTable("DocumentErasures", table =>
        {
            table.HasCheckConstraint(
                "CK_DocumentErasures_File",
                "([DocumentId] IS NOT NULL AND [SubmissionId] IS NULL) OR ([DocumentId] IS NULL AND [SubmissionId] IS NOT NULL)");

            // Silmeyi ve dosyanın kaldırıldığı gün dışındaki her değişikliği durdurur. EF kendisi kurmaz, migration'daki SQL kurar.
            table.HasTrigger("TR_DocumentErasures_Keep");
        });

        erasure.Property(e => e.TypeCode).HasMaxLength(64);
        erasure.Property(e => e.ApprovedAtUtc).HasConversion(time => time, time => DateTime.SpecifyKind(time, DateTimeKind.Utc));
        erasure.Property(e => e.FileRemovedAtUtc)
            .HasConversion(time => time, time => DateTime.SpecifyKind(time!.Value, DateTimeKind.Utc));
        erasure.Property(e => e.ApprovedByUserId).HasMaxLength(450);
        erasure.Property(e => e.ApprovedByName).HasMaxLength(128);
        erasure.Property(e => e.ApprovedByEmail).HasMaxLength(256);

        erasure.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        erasure.HasOne<EmployeeDocument>().WithMany().HasForeignKey(e => e.DocumentId).OnDelete(DeleteBehavior.Restrict);
        erasure.HasOne<DocumentSubmission>().WithMany().HasForeignKey(e => e.SubmissionId).OnDelete(DeleteBehavior.Restrict);

        // Bir belge bir kez silinir.
        erasure.HasIndex(e => e.DocumentId).IsUnique();
        erasure.HasIndex(e => e.SubmissionId).IsUnique();
        erasure.HasIndex(e => e.FileRemovedAtUtc).HasFilter("[FileRemovedAtUtc] IS NULL");
    }
}
