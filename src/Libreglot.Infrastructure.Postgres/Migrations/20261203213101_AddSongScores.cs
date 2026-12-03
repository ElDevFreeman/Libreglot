using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libreglot.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddSongScores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BestScore",
                schema: "libreglot",
                table: "Songs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LineScores",
                schema: "libreglot",
                table: "Songs",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BestScore",
                schema: "libreglot",
                table: "Songs");

            migrationBuilder.DropColumn(
                name: "LineScores",
                schema: "libreglot",
                table: "Songs");
        }
    }
}
