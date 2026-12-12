using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libreglot.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class KeepLyricsOnDevices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LyricsId",
                schema: "libreglot",
                table: "Songs",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            // The lyrics stay on the devices now (they download them again from LRCLIB): none are kept here any more.
            migrationBuilder.Sql("""UPDATE libreglot."Songs" SET "Lyrics" = '' WHERE "Lyrics" <> '';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LyricsId",
                schema: "libreglot",
                table: "Songs");
        }
    }
}
