using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ITManagement.Infrastructure.Persistence.PostgreSqlMigrations
{
    /// <inheritdoc />
    public partial class AddMachineLockAndEncryption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Encrypted",
                table: "profile_files",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LockReason",
                table: "assets",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LockState",
                table: "assets",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Unlocked");

            migrationBuilder.AddColumn<DateTime>(
                name: "LockedAt",
                table: "assets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LockedById",
                table: "assets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WrappedKey",
                table: "assets",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Encrypted",
                table: "profile_files");

            migrationBuilder.DropColumn(
                name: "LockReason",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "LockState",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "LockedAt",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "LockedById",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "WrappedKey",
                table: "assets");
        }
    }
}
