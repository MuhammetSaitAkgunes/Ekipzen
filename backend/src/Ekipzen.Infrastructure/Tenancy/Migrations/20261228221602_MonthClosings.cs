using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class MonthClosings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PayRules_Month",
                table: "PayRules");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EmployeeWages_Month",
                table: "EmployeeWages");

            migrationBuilder.CreateTable(
                name: "MonthClosings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    CreationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClosedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ClosedByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ReopenedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReopenedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReopenedByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ReopenedByRole = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ReopenReasonProtected = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthClosings", x => x.Id);
                    table.CheckConstraint("CK_MonthClosings_Month", "DAY([Month]) = 1");
                    table.CheckConstraint("CK_MonthClosings_Reopened", "([ReopenedAtUtc] IS NULL AND [ReopenedByUserId] IS NULL AND [ReopenedByName] IS NULL AND [ReopenedByRole] IS NULL AND [ReopenReasonProtected] IS NULL) OR ([ReopenedAtUtc] IS NOT NULL AND [ReopenedByUserId] IS NOT NULL AND [ReopenedByName] IS NOT NULL AND [ReopenedByRole] IS NOT NULL AND [ReopenReasonProtected] IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "ClosedEmployees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    MonthClosingId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    RecordProtected = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosedEmployees", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClosedEmployees_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClosedEmployees_MonthClosings_MonthClosingId",
                        column: x => x.MonthClosingId,
                        principalTable: "MonthClosings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PayRules_Month",
                table: "PayRules",
                sql: "[EmployeeId] IS NOT NULL OR DAY([EffectiveFrom]) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ClosedEmployees_EmployeeId",
                table: "ClosedEmployees",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ClosedEmployees_MonthClosingId_EmployeeId",
                table: "ClosedEmployees",
                columns: new[] { "MonthClosingId", "EmployeeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonthClosings_TenantId_CreationRequestId",
                table: "MonthClosings",
                columns: new[] { "TenantId", "CreationRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonthClosings_TenantId_Month",
                table: "MonthClosings",
                columns: new[] { "TenantId", "Month" },
                unique: true,
                filter: "[ReopenedAtUtc] IS NULL");

            migrationBuilder.Sql("""
                CREATE TRIGGER [TR_ClosedEmployees_Immutable] ON [ClosedEmployees] AFTER UPDATE, DELETE AS
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, N'Kapanan ayın donmuş kaydı değiştirilemez ve silinemez.', 1;
                END
                """);

            // Bir kapanışta değişebilen tek şey, bir kez geri açılmasıdır.
            migrationBuilder.Sql("""
                CREATE TRIGGER [TR_MonthClosings_Keep] ON [MonthClosings] AFTER UPDATE, DELETE AS
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    IF EXISTS (
                        SELECT [Id], [TenantId], [Month], [CreationRequestId], [ClosedAtUtc], [ClosedByUserId], [ClosedByName] FROM deleted
                        WHERE [ReopenedAtUtc] IS NULL
                        EXCEPT
                        SELECT [Id], [TenantId], [Month], [CreationRequestId], [ClosedAtUtc], [ClosedByUserId], [ClosedByName] FROM inserted)
                        OR EXISTS (SELECT 1 FROM deleted WHERE [ReopenedAtUtc] IS NOT NULL)
                        THROW 51000, N'Ay kapanışının kaydı değiştirilemez ve silinemez, yalnız geri açılabilir.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClosedEmployees");

            migrationBuilder.DropTable(
                name: "MonthClosings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PayRules_Month",
                table: "PayRules");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PayRules_Month",
                table: "PayRules",
                sql: "DAY([EffectiveFrom]) = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_EmployeeWages_Month",
                table: "EmployeeWages",
                sql: "DAY([EffectiveFrom]) = 1");
        }
    }
}
