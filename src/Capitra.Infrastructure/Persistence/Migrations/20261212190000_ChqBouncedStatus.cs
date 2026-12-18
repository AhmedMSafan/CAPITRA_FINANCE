using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The cheque status BOUNCED (set by Cheques Collection) gets its name, "Bounced", and is final like Rejected: the wallet no longer
    /// shows it in capitals or with a due date (Ahmed, 12 Dec 2026).
    /// </summary>
    public partial class ChqBouncedStatus : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "CHQ_LKP_STATUSES" ("STATUS_CODE", "NAME_EN", "NAME_AR", "IS_TERMINAL", "DISPLAY_ORDER", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'BOUNCED', 'Bounced', 'مرتد', true,
                       COALESCE((SELECT "DISPLAY_ORDER" FROM "CHQ_LKP_STATUSES" WHERE "STATUS_CODE" = 'REJECTED'), 90) + 1, true, 'SYSTEM', now(), 1
                ON CONFLICT ("STATUS_CODE") DO UPDATE SET "NAME_EN" = 'Bounced', "NAME_AR" = COALESCE("CHQ_LKP_STATUSES"."NAME_AR", 'مرتد'), "IS_TERMINAL" = true;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
