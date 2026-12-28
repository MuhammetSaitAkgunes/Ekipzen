using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class TimesheetEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TimesheetEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: true),
                    MealDays = table.Column<int>(type: "int", nullable: true),
                    ReasonProtected = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NoteProtected = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReplacesId = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    WithdrawnAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WithdrawnByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimesheetEntries", x => x.Id);
                    table.CheckConstraint("CK_TimesheetEntries_Dates", "[EndDate] >= [StartDate]");
                    table.CheckConstraint("CK_TimesheetEntries_Kind", "([Kind] = N'Absence' AND [ReasonProtected] IS NOT NULL AND [Minutes] IS NULL AND [MealDays] IS NULL) OR ([Kind] IN (N'Overtime', N'ExtraHours', N'RestDayWork', N'HolidayWork') AND [StartDate] = [EndDate] AND [Minutes] IS NOT NULL AND [Minutes] > 0 AND [ReasonProtected] IS NULL AND [MealDays] IS NULL) OR ([Kind] = N'MealDays' AND [MealDays] IS NOT NULL AND [MealDays] >= 0 AND [ReasonProtected] IS NULL AND [Minutes] IS NULL)");
                    table.ForeignKey(
                        name: "FK_TimesheetEntries_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TimesheetEntries_TimesheetEntries_ReplacesId",
                        column: x => x.ReplacesId,
                        principalTable: "TimesheetEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimesheetEntries_EmployeeId_StartDate",
                table: "TimesheetEntries",
                columns: new[] { "EmployeeId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TimesheetEntries_ReplacesId",
                table: "TimesheetEntries",
                column: "ReplacesId");

            migrationBuilder.CreateIndex(
                name: "IX_TimesheetEntries_StartDate",
                table: "TimesheetEntries",
                column: "StartDate");

            migrationBuilder.CreateIndex(
                name: "IX_TimesheetEntries_TenantId_CreationRequestId",
                table: "TimesheetEntries",
                columns: new[] { "TenantId", "CreationRequestId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimesheetEntries");
        }
    }
}
