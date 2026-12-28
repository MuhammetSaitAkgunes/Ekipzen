using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class PayrollFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Gender",
                table: "Employees",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PayrollFileDownloads",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Format = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    RowCount = table.Column<int>(type: "int", nullable: false),
                    DownloadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DownloadedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DownloadedByRole = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DownloadedByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    DownloadedByEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollFileDownloads", x => x.Id);
                    table.CheckConstraint("CK_PayrollFileDownloads_Month", "DAY([Month]) = 1");
                    table.CheckConstraint("CK_PayrollFileDownloads_Role", "[DownloadedByRole] <> N'Employee'");
                });

            // Bundan sonrası üretilmedi, elle yazıldı: migration yeniden üretilirse bunlar da taşınır.
            // "University" o güne kadar "Yüksekokul ya da üniversite" demekti; hangisi olduğu bilinmediği için tahmin edilmez.
            migrationBuilder.Sql("UPDATE [Employees] SET [EducationLevel] = N'HigherEducation' WHERE [EducationLevel] = N'University'");

            migrationBuilder.Sql("""
                CREATE TRIGGER [TR_PayrollFileDownloads_Immutable] ON [PayrollFileDownloads] AFTER UPDATE, DELETE AS
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, N'Dosya indirme kaydı değiştirilemez ve silinemez.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Önceki sürüm yalnız birleşik seçeneği tanır; ayrım geri dönüşte kaybolur.
            migrationBuilder.Sql(
                "UPDATE [Employees] SET [EducationLevel] = N'University' WHERE [EducationLevel] IN (N'HigherEducation', N'College')");

            migrationBuilder.DropTable(
                name: "PayrollFileDownloads");

            migrationBuilder.DropColumn(
                name: "Gender",
                table: "Employees");
        }
    }
}
