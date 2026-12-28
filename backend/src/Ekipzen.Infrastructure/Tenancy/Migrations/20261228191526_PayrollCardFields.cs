using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class PayrollCardFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TerminationReasonProtected",
                table: "PastEmployments",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TerminationReasonProtected",
                table: "Employees",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EmployeePayrollStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    Insurance = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    IncentiveProtected = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    DisabilityProtected = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    AppliesMinimumWageExemption = table.Column<bool>(type: "bit", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeePayrollStatuses", x => x.Id);
                    table.CheckConstraint("CK_EmployeePayrollStatuses_Month", "DAY([EffectiveFrom]) = 1");
                    table.ForeignKey(
                        name: "FK_EmployeePayrollStatuses_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Employees_TerminationReason",
                table: "Employees",
                sql: "[TerminationReasonProtected] IS NULL OR [TerminationDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeePayrollStatuses_EmployeeId_EffectiveFrom",
                table: "EmployeePayrollStatuses",
                columns: new[] { "EmployeeId", "EffectiveFrom" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeePayrollStatuses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Employees_TerminationReason",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "TerminationReasonProtected",
                table: "PastEmployments");

            migrationBuilder.DropColumn(
                name: "TerminationReasonProtected",
                table: "Employees");
        }
    }
}
