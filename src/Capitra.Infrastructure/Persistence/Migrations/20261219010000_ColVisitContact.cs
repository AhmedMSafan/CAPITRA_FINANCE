using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// COL_VISITS.CONTACT_ID (Ahmed, 19 Dec 2026): the Visit contact logged by a visit's result, so the contact and its promise count for the
    /// visit's collector in Collector performance, whoever recorded the result.
    /// </summary>
    public partial class ColVisitContact : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CONTACT_ID",
                table: "COL_VISITS",
                type: "bigint",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CONTACT_ID",
                table: "COL_VISITS");
        }
    }
}
