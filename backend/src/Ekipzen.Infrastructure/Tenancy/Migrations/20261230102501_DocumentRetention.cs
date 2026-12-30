using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <inheritdoc />
    public partial class DocumentRetention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ErasedAtUtc",
                table: "EmployeeDocuments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ErasedAtUtc",
                table: "DocumentSubmissions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentErasures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    DocumentId = table.Column<int>(type: "int", nullable: true),
                    SubmissionId = table.Column<int>(type: "int", nullable: true),
                    TypeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KeptUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ApprovedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ApprovedByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ApprovedByEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    FileRemovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentErasures", x => x.Id);
                    table.CheckConstraint("CK_DocumentErasures_File", "([DocumentId] IS NOT NULL AND [SubmissionId] IS NULL) OR ([DocumentId] IS NULL AND [SubmissionId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_DocumentErasures_DocumentSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "DocumentSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentErasures_EmployeeDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "EmployeeDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentErasures_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RetentionSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Years = table.Column<int>(type: "int", nullable: false),
                    PreviousId = table.Column<int>(type: "int", nullable: true),
                    SetAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SetByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    SetByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionSettings", x => x.Id);
                    table.CheckConstraint("CK_RetentionSettings_Years", "[Years] BETWEEN 1 AND 40");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_EmployeeDocuments_Erased",
                table: "EmployeeDocuments",
                sql: "[ErasedAtUtc] IS NULL OR ([FileNameProtected] = N'' AND [DescriptionProtected] IS NULL AND [ExpiresOn] IS NULL AND ISNULL([WithdrawalReasonProtected], N'') = N'')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DocumentSubmissions_Erased",
                table: "DocumentSubmissions",
                sql: "[ErasedAtUtc] IS NULL OR ([FileNameProtected] = N'' AND [DescriptionProtected] IS NULL AND [ExpiresOn] IS NULL AND ISNULL([MessageToEmployeeProtected], N'') = N'')");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentErasures_DocumentId",
                table: "DocumentErasures",
                column: "DocumentId",
                unique: true,
                filter: "[DocumentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentErasures_EmployeeId",
                table: "DocumentErasures",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentErasures_FileRemovedAtUtc",
                table: "DocumentErasures",
                column: "FileRemovedAtUtc",
                filter: "[FileRemovedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentErasures_SubmissionId",
                table: "DocumentErasures",
                column: "SubmissionId",
                unique: true,
                filter: "[SubmissionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionSettings_TenantId_PreviousId",
                table: "RetentionSettings",
                columns: new[] { "TenantId", "PreviousId" },
                unique: true);

            // Üretilmedi, elle yazıldı: migration yeniden üretilirse bu da taşınır. Bir silme kaydında değişebilen tek şey,
            // dosyanın bir kez kaldırılmış olmasıdır.
            migrationBuilder.Sql("""
                CREATE TRIGGER [TR_DocumentErasures_Keep] ON [DocumentErasures] AFTER UPDATE, DELETE AS
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    IF EXISTS (
                        SELECT [Id], [TenantId], [EmployeeId], [DocumentId], [SubmissionId], [TypeCode],
                                [FileId], [KeptUntil], [ApprovedAtUtc], [ApprovedByUserId], [ApprovedByName], [ApprovedByEmail] FROM deleted
                        WHERE [FileRemovedAtUtc] IS NULL
                        EXCEPT
                        SELECT [Id], [TenantId], [EmployeeId], [DocumentId], [SubmissionId], [TypeCode],
                                [FileId], [KeptUntil], [ApprovedAtUtc], [ApprovedByUserId], [ApprovedByName], [ApprovedByEmail] FROM inserted)
                        OR EXISTS (SELECT 1 FROM deleted WHERE [FileRemovedAtUtc] IS NOT NULL)
                        THROW 51000, N'Silinen belgenin kaydı değiştirilemez ve silinemez, yalnız dosyasının kaldırıldığı yazılabilir.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Elle yazıldı: silinen belgenin kaydı kaybolur, boşaltılmış satırı da adsız belge olarak geri görünürdü.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [DocumentErasures])
                    THROW 51000, N'Bu firmada kalıcı olarak silinmiş belge var; saklama süresi tabloları geri alınamaz.', 1;
                """);

            migrationBuilder.DropTable(
                name: "DocumentErasures");

            migrationBuilder.DropTable(
                name: "RetentionSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EmployeeDocuments_Erased",
                table: "EmployeeDocuments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DocumentSubmissions_Erased",
                table: "DocumentSubmissions");

            migrationBuilder.DropColumn(
                name: "ErasedAtUtc",
                table: "EmployeeDocuments");

            migrationBuilder.DropColumn(
                name: "ErasedAtUtc",
                table: "DocumentSubmissions");
        }
    }
}
