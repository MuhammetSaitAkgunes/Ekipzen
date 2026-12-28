using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Platform.Migrations
{
    /// <inheritdoc />
    public partial class EmployeeLogins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantAccesses_UserId_TenantId",
                table: "TenantAccesses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantAccesses_Consent",
                table: "TenantAccesses");

            migrationBuilder.AddColumn<int>(
                name: "EmployeeId",
                table: "TenantAccesses",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GrantedByUserId",
                table: "TenantAccesses",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RevokedByUserId",
                table: "TenantAccesses",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedEmail",
                table: "AspNetUsers",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256);

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccesses_TenantId_EmployeeId",
                table: "TenantAccesses",
                columns: new[] { "TenantId", "EmployeeId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL AND [EmployeeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccesses_UserId_TenantId",
                table: "TenantAccesses",
                columns: new[] { "UserId", "TenantId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL AND [EmployeeId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccesses_UserId_TenantId_Employee",
                table: "TenantAccesses",
                columns: new[] { "UserId", "TenantId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL AND [EmployeeId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantAccesses_Consent",
                table: "TenantAccesses",
                sql: "[Role] IN (N'CompanyAdmin', N'Employee') OR ([ConsentGivenBy] IS NOT NULL AND LEN([ConsentGivenBy]) > 0 AND [ConsentDate] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantAccesses_Employee",
                table: "TenantAccesses",
                sql: "([Role] = N'Employee' AND [EmployeeId] IS NOT NULL AND [GrantedByUserId] IS NOT NULL) OR ([Role] <> N'Employee' AND [EmployeeId] IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Önceki sürüm bu rolü tanımaz ve satırları okuyamaz. Personel numarası da sütunuyla gideceği için kayıtlar
            // korunamaz; geri dönülürse çalışanların girişleri yeniden açılır.
            migrationBuilder.Sql("DELETE FROM [TenantAccesses] WHERE [Role] = N'Employee';");

            migrationBuilder.DropIndex(
                name: "IX_TenantAccesses_TenantId_EmployeeId",
                table: "TenantAccesses");

            migrationBuilder.DropIndex(
                name: "IX_TenantAccesses_UserId_TenantId",
                table: "TenantAccesses");

            migrationBuilder.DropIndex(
                name: "IX_TenantAccesses_UserId_TenantId_Employee",
                table: "TenantAccesses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantAccesses_Consent",
                table: "TenantAccesses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantAccesses_Employee",
                table: "TenantAccesses");

            migrationBuilder.DropColumn(
                name: "EmployeeId",
                table: "TenantAccesses");

            migrationBuilder.DropColumn(
                name: "GrantedByUserId",
                table: "TenantAccesses");

            migrationBuilder.DropColumn(
                name: "RevokedByUserId",
                table: "TenantAccesses");

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedEmail",
                table: "AspNetUsers",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccesses_UserId_TenantId",
                table: "TenantAccesses",
                columns: new[] { "UserId", "TenantId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantAccesses_Consent",
                table: "TenantAccesses",
                sql: "[Role] = N'CompanyAdmin' OR ([ConsentGivenBy] IS NOT NULL AND LEN([ConsentGivenBy]) > 0 AND [ConsentDate] IS NOT NULL)");
        }
    }
}
