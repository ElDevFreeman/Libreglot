using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libreglot.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "libreglot");

            migrationBuilder.CreateTable(
                name: "PracticeSessions",
                schema: "libreglot",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Activity = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CorrectAnswers = table.Column<int>(type: "integer", nullable: false),
                    TotalQuestions = table.Column<int>(type: "integer", nullable: false),
                    XpEarned = table.Column<int>(type: "integer", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OwnerId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: ""),
                    Pending = table.Column<bool>(type: "boolean", nullable: false),
                    StoredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PracticeSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Preferences",
                schema: "libreglot",
                columns: table => new
                {
                    OwnerId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Value = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StoredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Pending = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Preferences", x => new { x.OwnerId, x.Key });
                });

            migrationBuilder.CreateTable(
                name: "ReviewItems",
                schema: "libreglot",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Repetitions = table.Column<int>(type: "integer", nullable: false),
                    IntervalDays = table.Column<int>(type: "integer", nullable: false),
                    Ease = table.Column<double>(type: "double precision", nullable: false),
                    Lapses = table.Column<int>(type: "integer", nullable: false),
                    DueAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OwnerId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: ""),
                    Pending = table.Column<bool>(type: "boolean", nullable: false),
                    StoredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Songs",
                schema: "libreglot",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    VideoId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Artist = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Lyrics = table.Column<string>(type: "text", nullable: false),
                    LineCount = table.Column<int>(type: "integer", nullable: false),
                    DurationSeconds = table.Column<double>(type: "double precision", nullable: false),
                    OffsetSeconds = table.Column<double>(type: "double precision", nullable: false),
                    LinesDone = table.Column<int>(type: "integer", nullable: false),
                    TimesCompleted = table.Column<int>(type: "integer", nullable: false),
                    AddedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastPracticedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Deleted = table.Column<bool>(type: "boolean", nullable: false),
                    OwnerId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: ""),
                    Pending = table.Column<bool>(type: "boolean", nullable: false),
                    StoredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Songs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PracticeSessions_OwnerId_CourseId_CompletedAtUtc",
                schema: "libreglot",
                table: "PracticeSessions",
                columns: new[] { "OwnerId", "CourseId", "CompletedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PracticeSessions_OwnerId_StoredAtUtc",
                schema: "libreglot",
                table: "PracticeSessions",
                columns: new[] { "OwnerId", "StoredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Preferences_OwnerId_StoredAtUtc",
                schema: "libreglot",
                table: "Preferences",
                columns: new[] { "OwnerId", "StoredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewItems_OwnerId_CourseId_Kind_Key",
                schema: "libreglot",
                table: "ReviewItems",
                columns: new[] { "OwnerId", "CourseId", "Kind", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewItems_OwnerId_StoredAtUtc",
                schema: "libreglot",
                table: "ReviewItems",
                columns: new[] { "OwnerId", "StoredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Songs_OwnerId_CourseId",
                schema: "libreglot",
                table: "Songs",
                columns: new[] { "OwnerId", "CourseId" });

            migrationBuilder.CreateIndex(
                name: "IX_Songs_OwnerId_StoredAtUtc",
                schema: "libreglot",
                table: "Songs",
                columns: new[] { "OwnerId", "StoredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PracticeSessions",
                schema: "libreglot");

            migrationBuilder.DropTable(
                name: "Preferences",
                schema: "libreglot");

            migrationBuilder.DropTable(
                name: "ReviewItems",
                schema: "libreglot");

            migrationBuilder.DropTable(
                name: "Songs",
                schema: "libreglot");
        }
    }
}
