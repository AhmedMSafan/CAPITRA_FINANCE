using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Real estate developers come from CRM (Ahmed, 31 Dec 2026): MTG_DEVELOPERS.CLIENT_ID, the CRM customer with the Real Estate Developer role.
    /// </summary>
    public partial class DeveloperClient : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(name: "CLIENT_ID", table: "MTG_DEVELOPERS", type: "bigint", nullable: true);
            migrationBuilder.CreateIndex(name: "UQ_MTG_DEVELOPERS_CLIENT_ID", table: "MTG_DEVELOPERS", column: "CLIENT_ID", unique: true);
            migrationBuilder.AddForeignKey(name: "FK_MTG_DEVELOPERS_CRM_CLIENTS", table: "MTG_DEVELOPERS", column: "CLIENT_ID",
                principalTable: "CRM_CLIENTS", principalColumn: "CLIENT_ID", onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_MTG_DEVELOPERS_CRM_CLIENTS", table: "MTG_DEVELOPERS");
            migrationBuilder.DropIndex(name: "UQ_MTG_DEVELOPERS_CLIENT_ID", table: "MTG_DEVELOPERS");
            migrationBuilder.DropColumn(name: "CLIENT_ID", table: "MTG_DEVELOPERS");
        }
    }
}
