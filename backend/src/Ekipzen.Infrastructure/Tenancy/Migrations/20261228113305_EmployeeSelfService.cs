using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class EmployeeSelfService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MessageToEmployeeProtected",
                table: "LeaveRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequestedByEmployee",
                table: "LeaveRequests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "DocumentSubmissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    UploadRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TypeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                    DescriptionProtected = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    FileNameProtected = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    FileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SizeBytes = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    MessageToEmployeeProtected = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    DocumentId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentSubmissions", x => x.Id);
                    table.CheckConstraint("CK_DocumentSubmissions_Status", "([Status] = N'Pending' AND [ClosedAtUtc] IS NULL AND [DocumentId] IS NULL) OR ([Status] = N'Accepted' AND [ClosedAtUtc] IS NOT NULL AND [DocumentId] IS NOT NULL) OR ([Status] = N'Rejected' AND [ClosedAtUtc] IS NOT NULL AND [DocumentId] IS NULL AND [MessageToEmployeeProtected] IS NOT NULL) OR ([Status] = N'TakenBack' AND [ClosedAtUtc] IS NOT NULL AND [DocumentId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_DocumentSubmissions_EmployeeDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "EmployeeDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentSubmissions_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentSubmissions_DocumentId",
                table: "DocumentSubmissions",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentSubmissions_EmployeeId",
                table: "DocumentSubmissions",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentSubmissions_Status",
                table: "DocumentSubmissions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentSubmissions_TenantId_UploadRequestId",
                table: "DocumentSubmissions",
                columns: new[] { "TenantId", "UploadRequestId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentSubmissions");

            migrationBuilder.DropColumn(
                name: "MessageToEmployeeProtected",
                table: "LeaveRequests");

            migrationBuilder.DropColumn(
                name: "RequestedByEmployee",
                table: "LeaveRequests");
        }
    }
}
