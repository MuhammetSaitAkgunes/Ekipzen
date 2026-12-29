using Ekipzen.Domain.PayrollFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekipzen.Infrastructure.PayrollFiles;

internal sealed class PayrollFileDownloadConfiguration : IEntityTypeConfiguration<PayrollFileDownload>
{
    public void Configure(EntityTypeBuilder<PayrollFileDownload> download)
    {
        download.ToTable("PayrollFileDownloads", table =>
        {
            table.HasCheckConstraint("CK_PayrollFileDownloads_Month", "DAY([Month]) = 1");
            table.HasCheckConstraint("CK_PayrollFileDownloads_Role", "[DownloadedByRole] <> N'Employee'");

            // Değiştirmeyi ve silmeyi durdurur. EF tetikleyiciyi kendisi kurmaz, migration'daki SQL kurar.
            table.HasTrigger("TR_PayrollFileDownloads_Immutable");
        });

        download.Property(d => d.Kind).HasConversion<string>().HasMaxLength(32);
        download.Property(d => d.Format).HasMaxLength(32);
        download.Property(d => d.DownloadedByUserId).HasMaxLength(450);
        download.Property(d => d.DownloadedByRole).HasConversion<string>().HasMaxLength(32);
        download.Property(d => d.DownloadedByName).HasMaxLength(128);
        download.Property(d => d.DownloadedByEmail).HasMaxLength(256);
    }
}
