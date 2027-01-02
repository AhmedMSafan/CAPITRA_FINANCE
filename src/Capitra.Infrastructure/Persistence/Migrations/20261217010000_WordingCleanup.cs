using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Wording kept in the database (Ahmed, 16 Dec 2026: no old terms): the End of Day task of Consumer Finance (was "Retail Lending"),
    /// the workflow process name (was "FINOVA Workflow Engine") and FINOVA in the journal source names and descriptions.
    /// </summary>
    public partial class WordingCleanup : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "EOD_JOBS" SET "NAME_EN" = 'Consumer Finance: daily accrual and arrears'
                 WHERE "JOB_CODE" = 'LND_DAILY' AND "NAME_EN" IS DISTINCT FROM 'Consumer Finance: daily accrual and arrears';
                UPDATE "WFE_DEFINITION_VERSIONS" SET "BPMN_XML" = replace("BPMN_XML", 'name="FINOVA Workflow Engine"', 'name="CAPITRA Workflow"')
                 WHERE "BPMN_XML" LIKE '%name="FINOVA Workflow Engine"%';
                UPDATE "GL_JOURNAL_SOURCES" SET "SOURCE_NAME_EN" = replace("SOURCE_NAME_EN", 'FINOVA', 'CAPITRA'),
                       "DESCRIPTION" = replace("DESCRIPTION", 'FINOVA', 'CAPITRA')
                 WHERE "SOURCE_NAME_EN" LIKE '%FINOVA%' OR "DESCRIPTION" LIKE '%FINOVA%';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
