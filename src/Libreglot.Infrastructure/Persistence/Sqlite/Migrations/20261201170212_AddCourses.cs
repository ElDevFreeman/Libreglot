using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libreglot.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PracticeSessions_CompletedAtUtc",
                table: "PracticeSessions");

            migrationBuilder.AddColumn<string>(
                name: "CourseId",
                table: "PracticeSessions",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            // Everything recorded before courses existed was English for Spanish speakers.
            migrationBuilder.Sql("UPDATE PracticeSessions SET CourseId = 'en-es' WHERE CourseId = '';");

            migrationBuilder.CreateTable(
                name: "Preferences",
                columns: table => new
                {
                    Key = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Value = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Preferences", x => x.Key);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PracticeSessions_CourseId_CompletedAtUtc",
                table: "PracticeSessions",
                columns: new[] { "CourseId", "CompletedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Preferences");

            migrationBuilder.DropIndex(
                name: "IX_PracticeSessions_CourseId_CompletedAtUtc",
                table: "PracticeSessions");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "PracticeSessions");

            migrationBuilder.CreateIndex(
                name: "IX_PracticeSessions_CompletedAtUtc",
                table: "PracticeSessions",
                column: "CompletedAtUtc");
        }
    }
}
