using ITManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ITManagement.Infrastructure.Persistence.PostgreSqlMigrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261204213000_AddTicketAssetRelation")]
    public partial class AddTicketAssetRelation : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssetId",
                table: "tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_tickets_AssetId",
                table: "tickets",
                column: "AssetId");

            migrationBuilder.AddForeignKey(
                name: "FK_tickets_assets_AssetId",
                table: "tickets",
                column: "AssetId",
                principalTable: "assets",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_tickets_assets_AssetId",
                table: "tickets");

            migrationBuilder.DropIndex(
                name: "IX_tickets_AssetId",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "AssetId",
                table: "tickets");
        }
    }
}
