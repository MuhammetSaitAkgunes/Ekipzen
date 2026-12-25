using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class Garnishments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Garnishments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Office = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FileNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Creditor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DocumentId = table.Column<int>(type: "int", nullable: true),
                    ServedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    DeductionType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DebtAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RateNumerator = table.Column<int>(type: "int", nullable: true),
                    RateDenominator = table.Column<int>(type: "int", nullable: true),
                    MonthlyAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ClosedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Garnishments", x => x.Id);
                    table.CheckConstraint("CK_Garnishments_Closed", "([Status] = N'Closed' AND [ClosedOn] IS NOT NULL AND [SortOrder] IS NULL) OR ([Status] <> N'Closed' AND [ClosedOn] IS NULL AND [SortOrder] IS NOT NULL)");
                    table.CheckConstraint("CK_Garnishments_Rate", "([RateNumerator] IS NULL AND [RateDenominator] IS NULL AND [MonthlyAmount] IS NOT NULL) OR ([RateNumerator] > 0 AND [RateDenominator] IS NOT NULL AND [RateDenominator] >= [RateNumerator])");
                    table.ForeignKey(
                        name: "FK_Garnishments_EmployeeDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "EmployeeDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Garnishments_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Garnishments_DocumentId",
                table: "Garnishments",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_Garnishments_EmployeeId_SortOrder",
                table: "Garnishments",
                columns: new[] { "EmployeeId", "SortOrder" },
                unique: true,
                filter: "[SortOrder] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Garnishments_TenantId_CreationRequestId",
                table: "Garnishments",
                columns: new[] { "TenantId", "CreationRequestId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Garnishments");
        }
    }
}
