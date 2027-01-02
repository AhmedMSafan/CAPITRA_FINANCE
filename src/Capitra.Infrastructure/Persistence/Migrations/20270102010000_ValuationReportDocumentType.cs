using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The Valuation report document type (Ahmed, 2 Jan 2027): a valuation's report, uploaded on the Portfolio valuation screen, is kept as the
    /// portfolio's VALUATION_REPORT document. No model change.
    /// </summary>
    public partial class ValuationReportDocumentType : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "ADM_LKP_DOCUMENT_TYPES" ("DOCUMENT_TYPE_CODE", "DOCUMENT_TYPE_NAME", "DOCUMENT_TYPE_NAME_AR", "GROUP_CODE", "ALLOWED_EXTENSIONS",
                       "MAX_FILE_SIZE_MB", "IS_MANDATORY", "IS_EXPIRY_REQUIRED", "IS_ACTIVE", "SORT_ORDER", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'VALUATION_REPORT', 'Valuation report', 'تقرير التقييم', 'MORTGAGE', 'pdf,jpg,jpeg,png', 20, false, false, true, 10, 'SYSTEM', now(), 0
                 WHERE NOT EXISTS (SELECT 1 FROM "ADM_LKP_DOCUMENT_TYPES" WHERE "DOCUMENT_TYPE_CODE" = 'VALUATION_REPORT');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "ADM_LKP_DOCUMENT_TYPES" t WHERE t."DOCUMENT_TYPE_CODE" = 'VALUATION_REPORT'
                   AND NOT EXISTS (SELECT 1 FROM "MTG_PURCHASED_PORTFOLIO_DOCUMENTS" d WHERE d."DOCUMENT_TYPE_CODE" = t."DOCUMENT_TYPE_CODE");
                """);
        }
    }
}
