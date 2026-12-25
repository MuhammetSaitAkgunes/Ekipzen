using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <summary>İlk firma tabloları: personel ve TC özetinin firmaya özel anahtarı.</summary>
    public partial class Employees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Employees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    CreationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NationalIdProtected = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    NationalIdHash = table.Column<byte[]>(type: "binary(32)", nullable: true),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EducationLevel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EmergencyContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    EmergencyContactPhone = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    HireDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TerminationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    JobTitle = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Department = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    OccupationCode = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    ContractType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    WorkType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    IbanProtected = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Employees", x => x.Id);
                    table.CheckConstraint("CK_Employees_TerminationDate", "[TerminationDate] IS NULL OR [TerminationDate] >= [HireDate]");
                });

            migrationBuilder.CreateTable(
                name: "NationalIdKeys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    ProtectedKey = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NationalIdKeys", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_TenantId_CreationRequestId",
                table: "Employees",
                columns: new[] { "TenantId", "CreationRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_TenantId_NationalIdHash",
                table: "Employees",
                columns: new[] { "TenantId", "NationalIdHash" },
                unique: true,
                filter: "[NationalIdHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NationalIdKeys_TenantId",
                table: "NationalIdKeys",
                column: "TenantId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Employees");

            migrationBuilder.DropTable(
                name: "NationalIdKeys");
        }
    }
}
