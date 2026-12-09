using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ITManagement.Infrastructure.Persistence.PostgreSqlMigrations
{
    /// <inheritdoc />
    public partial class AddProfileFileBlobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "profile_file_blobs",
                columns: table => new
                {
                    StorageKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profile_file_blobs", x => x.StorageKey);
                    table.ForeignKey(
                        name: "FK_profile_file_blobs_local_profiles_ProfileId",
                        column: x => x.ProfileId,
                        principalTable: "local_profiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_profile_file_blobs_AssetId_UserId_ProfileId",
                table: "profile_file_blobs",
                columns: new[] { "AssetId", "UserId", "ProfileId" });

            migrationBuilder.CreateIndex(
                name: "IX_profile_file_blobs_ProfileId",
                table: "profile_file_blobs",
                column: "ProfileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "profile_file_blobs");
        }
    }
}
