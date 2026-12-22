using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A warning when a consumer finance's item mentions a banned good (Ahmed, 22 Dec 2026): CF line parameter LND.BANNED_GOODS_WARNING, approved
    /// default Yes. New Finance and Credit approval warn; the user confirms to continue.
    /// </summary>
    public partial class BannedGoodsWarning : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "LND_PARAMETER_VALUES" ("PARAMETER_CODE", "SCOPE_CODE", "VALUE_TEXT", "EFFECTIVE_FROM_DATE", "DECISION_REFERENCE", "REQUEST_REASON",
                    "STATUS_CODE", "REQUESTED_BY", "REQUESTED_AT", "DECIDED_BY", "DECIDED_AT", "DECISION_NOTES", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'LND.BANNED_GOODS_WARNING', 'CF', 'true', DATE '2026-01-01', 'Decree 83/2021; FRA circular Sep 2026', 'Default (Ahmed, 22 Dec 2026)',
                       'APPROVED', 'SYSTEM', now(), 'SYSTEM', now(), 'Default', 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "LND_PARAMETER_VALUES" x WHERE x."PARAMETER_CODE" = 'LND.BANNED_GOODS_WARNING' AND x."SCOPE_CODE" = 'CF');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "LND_PARAMETER_VALUES" WHERE "PARAMETER_CODE" = 'LND.BANNED_GOODS_WARNING' AND "REQUESTED_BY" = 'SYSTEM';""");
        }
    }
}
