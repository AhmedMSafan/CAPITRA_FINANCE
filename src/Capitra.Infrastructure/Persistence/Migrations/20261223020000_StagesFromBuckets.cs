using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The provision stages come from the provision table (Ahmed, 23 Dec 2026): LND.STAGE_2_FROM_BUCKET and LND.STAGE_3_FROM_BUCKET (approved
    /// defaults 2 and 3) replace LND.STAGE_2_AFTER_DAYS and LND.STAGE_3_AFTER_DAYS, which are removed. Data only; the model does not change.
    /// </summary>
    public partial class StagesFromBuckets : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "LND_PARAMETER_VALUES" WHERE "PARAMETER_CODE" IN ('LND.STAGE_2_AFTER_DAYS', 'LND.STAGE_3_AFTER_DAYS');
                INSERT INTO "LND_PARAMETER_VALUES" ("PARAMETER_CODE", "SCOPE_CODE", "VALUE_TEXT", "EFFECTIVE_FROM_DATE", "DECISION_REFERENCE", "REQUEST_REASON",
                    "STATUS_CODE", "REQUESTED_BY", "REQUESTED_AT", "DECIDED_BY", "DECIDED_AT", "DECISION_NOTES", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.code, 'CF', v.val, DATE '2026-01-01', 'EAS 47; FRA Decree 137/2025', 'Default (Ahmed, 23 Dec 2026)',
                       'APPROVED', 'SYSTEM', now(), 'SYSTEM', now(), 'Default', 'SYSTEM', now(), 0
                  FROM (VALUES ('LND.STAGE_2_FROM_BUCKET', '2'), ('LND.STAGE_3_FROM_BUCKET', '3')) v(code, val)
                 WHERE NOT EXISTS (SELECT 1 FROM "LND_PARAMETER_VALUES" x WHERE x."PARAMETER_CODE" = v.code AND x."SCOPE_CODE" = 'CF');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "LND_PARAMETER_VALUES" WHERE "PARAMETER_CODE" IN ('LND.STAGE_2_FROM_BUCKET', 'LND.STAGE_3_FROM_BUCKET');""");
        }
    }
}
