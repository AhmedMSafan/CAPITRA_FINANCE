using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A bank rule keeps its approved values while a change waits for approval (Ahmed, 22 Dec 2026): a rejected or cancelled change brings the
    /// rule back as it was, instead of leaving it inactive.
    /// </summary>
    public partial class BankRulePrevious : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PREVIOUS_JSON",
                table: "TRS_BANK_RULES",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "PREVIOUS_JSON", table: "TRS_BANK_RULES");
        }
    }
}
