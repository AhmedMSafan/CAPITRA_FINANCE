using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Treasury entries post as soon as they are made, with no GL approval, like FACTORING (asked by Ahmed, 11 Dec 2026: entries made
    /// inside the application need no approval to post). The journal source TREASURY already existed in some databases with approval
    /// required and no auto-post, so tranche entries waited and the bank balances stayed at zero.
    /// </summary>
    public partial class TrsTreasurySourceAutoPost : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "GL_JOURNAL_SOURCES" t
                   SET "IS_APPROVAL_REQUIRED" = f."IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED" = f."IS_AUTO_POST_ALLOWED",
                       "UPDATED_BY" = 'SYSTEM', "UPDATED_AT" = now(), "ROW_VERSION" = t."ROW_VERSION" + 1
                  FROM "GL_JOURNAL_SOURCES" f
                 WHERE t."SOURCE_CODE" = 'TREASURY' AND f."SOURCE_CODE" = 'FACTORING'
                   AND (t."IS_APPROVAL_REQUIRED" IS DISTINCT FROM f."IS_APPROVAL_REQUIRED" OR t."IS_AUTO_POST_ALLOWED" IS DISTINCT FROM f."IS_AUTO_POST_ALLOWED");
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
