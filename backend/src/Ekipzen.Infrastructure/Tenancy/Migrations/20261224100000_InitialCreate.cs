using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekipzen.Infrastructure.Tenancy.Migrations
{
    /// <summary>
    /// Bilerek boş: ilk firma tabloları personel kaydıyla gelir. Kaydı yine de yazılır, böylece
    /// kurulmuş bir veritabanı şema denetimine baştan girer.
    /// </summary>
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
