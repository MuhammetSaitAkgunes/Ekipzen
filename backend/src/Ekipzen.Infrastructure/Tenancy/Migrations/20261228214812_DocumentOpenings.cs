using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class DocumentOpenings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentOpenings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    DocumentId = table.Column<int>(type: "int", nullable: true),
                    SubmissionId = table.Column<int>(type: "int", nullable: true),
                    OpenedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OpenedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    OpenedByRole = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OpenedByEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    OpenedByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentOpenings", x => x.Id);
                    table.CheckConstraint("CK_DocumentOpenings_File", "([DocumentId] IS NOT NULL AND [SubmissionId] IS NULL) OR ([DocumentId] IS NULL AND [SubmissionId] IS NOT NULL)");
                    table.CheckConstraint("CK_DocumentOpenings_Name", "([OpenedByRole] = N'Employee' AND [OpenedByName] IS NULL) OR ([OpenedByRole] <> N'Employee' AND [OpenedByName] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_DocumentOpenings_DocumentSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "DocumentSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentOpenings_EmployeeDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "EmployeeDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentOpenings_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentOpenings_DocumentId",
                table: "DocumentOpenings",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentOpenings_EmployeeId_TenantId",
                table: "DocumentOpenings",
                columns: new[] { "EmployeeId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentOpenings_SubmissionId",
                table: "DocumentOpenings",
                column: "SubmissionId");

            // Üretilmedi, elle yazıldı: migration yeniden üretilirse bu da taşınır.
            migrationBuilder.Sql("""
                CREATE TRIGGER [TR_DocumentOpenings_Immutable] ON [DocumentOpenings] AFTER UPDATE, DELETE AS
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, N'Belge erişim kaydı değiştirilemez ve silinemez.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentOpenings");
        }
    }
}
