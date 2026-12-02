using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libreglot.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddOwners : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_Preferences",
                table: "Preferences");

            migrationBuilder.DropIndex(
                name: "IX_PracticeSessions_CourseId_CompletedAtUtc",
                table: "PracticeSessions");

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "Preferences",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "PracticeSessions",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Preferences",
                table: "Preferences",
                columns: new[] { "OwnerId", "Key" });

            migrationBuilder.CreateIndex(
                name: "IX_PracticeSessions_OwnerId_CourseId_CompletedAtUtc",
                table: "PracticeSessions",
                columns: new[] { "OwnerId", "CourseId", "CompletedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_Preferences",
                table: "Preferences");

            migrationBuilder.DropIndex(
                name: "IX_PracticeSessions_OwnerId_CourseId_CompletedAtUtc",
                table: "PracticeSessions");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Preferences");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "PracticeSessions");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Preferences",
                table: "Preferences",
                column: "Key");

            migrationBuilder.CreateIndex(
                name: "IX_PracticeSessions_CourseId_CompletedAtUtc",
                table: "PracticeSessions",
                columns: new[] { "CourseId", "CompletedAtUtc" });
        }
    }
}
