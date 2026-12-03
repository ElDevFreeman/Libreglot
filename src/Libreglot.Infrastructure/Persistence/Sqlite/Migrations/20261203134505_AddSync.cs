using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Libreglot.Infrastructure.Persistence.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Deleted",
                table: "Songs",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Pending",
                table: "Songs",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "StoredAtUtc",
                table: "Songs",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAtUtc",
                table: "Songs",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<bool>(
                name: "Pending",
                table: "ReviewItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "StoredAtUtc",
                table: "ReviewItems",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAtUtc",
                table: "ReviewItems",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<bool>(
                name: "Pending",
                table: "Preferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "StoredAtUtc",
                table: "Preferences",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAtUtc",
                table: "Preferences",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<bool>(
                name: "Pending",
                table: "PracticeSessions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "StoredAtUtc",
                table: "PracticeSessions",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "IX_Songs_OwnerId_StoredAtUtc",
                table: "Songs",
                columns: new[] { "OwnerId", "StoredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewItems_OwnerId_StoredAtUtc",
                table: "ReviewItems",
                columns: new[] { "OwnerId", "StoredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Preferences_OwnerId_StoredAtUtc",
                table: "Preferences",
                columns: new[] { "OwnerId", "StoredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PracticeSessions_OwnerId_StoredAtUtc",
                table: "PracticeSessions",
                columns: new[] { "OwnerId", "StoredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Songs_OwnerId_StoredAtUtc",
                table: "Songs");

            migrationBuilder.DropIndex(
                name: "IX_ReviewItems_OwnerId_StoredAtUtc",
                table: "ReviewItems");

            migrationBuilder.DropIndex(
                name: "IX_Preferences_OwnerId_StoredAtUtc",
                table: "Preferences");

            migrationBuilder.DropIndex(
                name: "IX_PracticeSessions_OwnerId_StoredAtUtc",
                table: "PracticeSessions");

            migrationBuilder.DropColumn(
                name: "Deleted",
                table: "Songs");

            migrationBuilder.DropColumn(
                name: "Pending",
                table: "Songs");

            migrationBuilder.DropColumn(
                name: "StoredAtUtc",
                table: "Songs");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "Songs");

            migrationBuilder.DropColumn(
                name: "Pending",
                table: "ReviewItems");

            migrationBuilder.DropColumn(
                name: "StoredAtUtc",
                table: "ReviewItems");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "ReviewItems");

            migrationBuilder.DropColumn(
                name: "Pending",
                table: "Preferences");

            migrationBuilder.DropColumn(
                name: "StoredAtUtc",
                table: "Preferences");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "Preferences");

            migrationBuilder.DropColumn(
                name: "Pending",
                table: "PracticeSessions");

            migrationBuilder.DropColumn(
                name: "StoredAtUtc",
                table: "PracticeSessions");
        }
    }
}
