using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class Leaves : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LeaveRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TypeProtected = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsAnnual = table.Column<bool>(type: "bit", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NoteProtected = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Days = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DecidedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReasonProtected = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveRequests", x => x.Id);
                    table.CheckConstraint("CK_LeaveRequests_Dates", "[EndDate] >= [StartDate]");
                    table.CheckConstraint("CK_LeaveRequests_Status", "([Status] = N'Pending' AND [DecidedAtUtc] IS NULL AND [CancelledAtUtc] IS NULL AND [Days] IS NULL) OR ([Status] = N'Approved' AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL AND [Days] > 0) OR ([Status] = N'Rejected' AND [DecidedAtUtc] IS NOT NULL AND [CancelledAtUtc] IS NULL AND [Days] IS NULL) OR ([Status] = N'Cancelled' AND [CancelledAtUtc] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkPatterns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkPatterns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkPatterns_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LeaveMovements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Days = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    LeaveRequestId = table.Column<int>(type: "int", nullable: true),
                    CreationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NoteProtected = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveMovements", x => x.Id);
                    table.CheckConstraint("CK_LeaveMovements_Kind", "([Kind] = N'Opening' AND [LeaveRequestId] IS NULL AND [CreationRequestId] IS NOT NULL) OR ([Kind] = N'Adjustment' AND [LeaveRequestId] IS NULL AND [CreationRequestId] IS NOT NULL AND [Days] <> 0) OR ([Kind] = N'Usage' AND [LeaveRequestId] IS NOT NULL AND [CreationRequestId] IS NULL AND [Days] < 0) OR ([Kind] = N'UsageReversal' AND [LeaveRequestId] IS NOT NULL AND [CreationRequestId] IS NULL AND [Days] > 0)");
                    table.ForeignKey(
                        name: "FK_LeaveMovements_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LeaveMovements_LeaveRequests_LeaveRequestId",
                        column: x => x.LeaveRequestId,
                        principalTable: "LeaveRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkPatternDays",
                columns: table => new
                {
                    WorkPatternId = table.Column<int>(type: "int", nullable: false),
                    Day = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkPatternDays", x => new { x.WorkPatternId, x.Day });
                    table.CheckConstraint("CK_WorkPatternDays_Minutes", "([Kind] = N'Work' AND [Minutes] > 0) OR ([Kind] <> N'Work' AND [Minutes] = 0)");
                    table.ForeignKey(
                        name: "FK_WorkPatternDays_WorkPatterns_WorkPatternId",
                        column: x => x.WorkPatternId,
                        principalTable: "WorkPatterns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveMovements_EmployeeId_Date",
                table: "LeaveMovements",
                columns: new[] { "EmployeeId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveMovements_LeaveRequestId_Kind",
                table: "LeaveMovements",
                columns: new[] { "LeaveRequestId", "Kind" },
                unique: true,
                filter: "[LeaveRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveMovements_TenantId_CreationRequestId",
                table: "LeaveMovements",
                columns: new[] { "TenantId", "CreationRequestId" },
                unique: true,
                filter: "[CreationRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_EmployeeId_StartDate",
                table: "LeaveRequests",
                columns: new[] { "EmployeeId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_Status_StartDate",
                table: "LeaveRequests",
                columns: new[] { "Status", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_TenantId_CreationRequestId",
                table: "LeaveRequests",
                columns: new[] { "TenantId", "CreationRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkPatterns_EmployeeId",
                table: "WorkPatterns",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkPatterns_TenantId_EmployeeId_EffectiveFrom",
                table: "WorkPatterns",
                columns: new[] { "TenantId", "EmployeeId", "EffectiveFrom" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LeaveMovements");

            migrationBuilder.DropTable(
                name: "WorkPatternDays");

            migrationBuilder.DropTable(
                name: "LeaveRequests");

            migrationBuilder.DropTable(
                name: "WorkPatterns");
        }
    }
}
