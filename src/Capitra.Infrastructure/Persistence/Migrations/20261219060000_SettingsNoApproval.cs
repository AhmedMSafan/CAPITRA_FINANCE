using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Setup changes need no approval (Ahmed, 19 Dec 2026): a module setting or an approval type changes at once. Changes still waiting
    /// the old way are dropped (make them again).
    /// </summary>
    public partial class SettingsNoApproval : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "ADM_MODULE_SETTINGS" SET "PENDING_VALUE" = NULL, "PENDING_REASON" = NULL, "REQUESTED_BY" = NULL, "REQUESTED_AT" = NULL
                 WHERE "PENDING_VALUE" IS NOT NULL;
                UPDATE "WFE_APPROVAL_TYPES" SET "PENDING_JSON" = NULL, "PENDING_BY" = NULL, "PENDING_AT" = NULL
                 WHERE "PENDING_JSON" IS NOT NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
