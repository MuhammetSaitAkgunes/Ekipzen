using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class Payrolls : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApprovedPayrolls",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    MonthClosingId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    CreationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ApprovedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    WithdrawnAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WithdrawnByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    WithdrawnByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    WithdrawReasonProtected = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovedPayrolls", x => x.Id);
                    table.CheckConstraint("CK_ApprovedPayrolls_Month", "DAY([Month]) = 1");
                    table.CheckConstraint("CK_ApprovedPayrolls_Withdrawn", "([WithdrawnAtUtc] IS NULL AND [WithdrawnByUserId] IS NULL AND [WithdrawnByName] IS NULL AND [WithdrawReasonProtected] IS NULL) OR ([WithdrawnAtUtc] IS NOT NULL AND [WithdrawnByUserId] IS NOT NULL AND [WithdrawnByName] IS NOT NULL AND [WithdrawReasonProtected] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ApprovedPayrolls_MonthClosings_MonthClosingId",
                        column: x => x.MonthClosingId,
                        principalTable: "MonthClosings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MonthlyPayRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ValuesProtected = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyPayRecords", x => x.Id);
                    table.CheckConstraint("CK_MonthlyPayRecords_Month", "DAY([Month]) = 1");
                    table.ForeignKey(
                        name: "FK_MonthlyPayRecords_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    MealPayment = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EmployerDiscount = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollSettings", x => x.Id);
                    table.CheckConstraint("CK_PayrollSettings_Meal", "[MealPayment] IN (N'Cash', N'Card')");
                    table.CheckConstraint("CK_PayrollSettings_Month", "DAY([EffectiveFrom]) = 1");
                });

            migrationBuilder.CreateTable(
                name: "ApprovedPayslips",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    ApprovedPayrollId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    HiredOn = table.Column<DateOnly>(type: "date", nullable: false),
                    IsCalculated = table.Column<bool>(type: "bit", nullable: false),
                    RecordProtected = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovedPayslips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovedPayslips_ApprovedPayrolls_ApprovedPayrollId",
                        column: x => x.ApprovedPayrollId,
                        principalTable: "ApprovedPayrolls",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovedPayslips_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedPayrolls_Month",
                table: "ApprovedPayrolls",
                column: "Month");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedPayrolls_MonthClosingId",
                table: "ApprovedPayrolls",
                column: "MonthClosingId",
                unique: true,
                filter: "[WithdrawnAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedPayrolls_TenantId_CreationRequestId",
                table: "ApprovedPayrolls",
                columns: new[] { "TenantId", "CreationRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedPayslips_ApprovedPayrollId_EmployeeId_HiredOn",
                table: "ApprovedPayslips",
                columns: new[] { "ApprovedPayrollId", "EmployeeId", "HiredOn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedPayslips_EmployeeId",
                table: "ApprovedPayslips",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyPayRecords_EmployeeId_Month_Kind",
                table: "MonthlyPayRecords",
                columns: new[] { "EmployeeId", "Month", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyPayRecords_Month",
                table: "MonthlyPayRecords",
                column: "Month");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollSettings_TenantId_EffectiveFrom",
                table: "PayrollSettings",
                columns: new[] { "TenantId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE TRIGGER [TR_ApprovedPayslips_Immutable] ON [ApprovedPayslips] AFTER UPDATE, DELETE AS
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, N'Onaylanan bordronun donmuş kaydı değiştirilemez ve silinemez.', 1;
                END
                """);

            // Bir onayda değişebilen tek şey, bir kez geri alınmasıdır.
            migrationBuilder.Sql("""
                CREATE TRIGGER [TR_ApprovedPayrolls_Keep] ON [ApprovedPayrolls] AFTER UPDATE, DELETE AS
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    IF EXISTS (
                        SELECT [Id], [TenantId], [MonthClosingId], [Month], [CreationRequestId], [ApprovedAtUtc], [ApprovedByUserId], [ApprovedByName]
                        FROM deleted WHERE [WithdrawnAtUtc] IS NULL
                        EXCEPT
                        SELECT [Id], [TenantId], [MonthClosingId], [Month], [CreationRequestId], [ApprovedAtUtc], [ApprovedByUserId], [ApprovedByName]
                        FROM inserted)
                        OR EXISTS (SELECT 1 FROM deleted WHERE [WithdrawnAtUtc] IS NOT NULL)
                        THROW 51000, N'Bordro onayının kaydı değiştirilemez ve silinemez, yalnız geri alınabilir.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApprovedPayslips");

            migrationBuilder.DropTable(
                name: "MonthlyPayRecords");

            migrationBuilder.DropTable(
                name: "PayrollSettings");

            migrationBuilder.DropTable(
                name: "ApprovedPayrolls");
        }
    }
}
