using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// iScore belongs to the customer, for every module (Ahmed, 27 Dec 2026): LND_ISCORE_INQUIRIES becomes CRM_ISCORE_INQUIRIES, LOAN_ID becomes
    /// REFERENCE_ID with MODULE_CODE (LND) and REFERENCE_TEXT (the finance number). The setting LND.ISCORE_MODE becomes CRM.ISCORE_MODE; the CF
    /// line parameter LND.ISCORE_VALID_DAYS becomes the CRM setting CRM.ISCORE_VALID_DAYS (its values are dropped: the setting starts at 30).
    /// The consumer finance rule CRM.CONSENTS_BEFORE_CREDIT becomes LND.CONSENTS_BEFORE_CREDIT, with its value.
    /// </summary>
    public partial class IscoreToCrm : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_LND_ISCORE_INQUIRIES_LOAN_ID", table: "LND_ISCORE_INQUIRIES");
            migrationBuilder.RenameTable(name: "LND_ISCORE_INQUIRIES", newName: "CRM_ISCORE_INQUIRIES");
            migrationBuilder.Sql("""
                ALTER TABLE "CRM_ISCORE_INQUIRIES" RENAME CONSTRAINT "PK_LND_ISCORE_INQUIRIES" TO "PK_CRM_ISCORE_INQUIRIES";
                ALTER INDEX "IX_LND_ISCORE_INQUIRIES_CLIENT_ID" RENAME TO "IX_CRM_ISCORE_INQUIRIES_CLIENT_ID";
                """);
            migrationBuilder.RenameColumn(name: "LOAN_ID", table: "CRM_ISCORE_INQUIRIES", newName: "REFERENCE_ID");
            migrationBuilder.AddColumn<string>(name: "MODULE_CODE", table: "CRM_ISCORE_INQUIRIES", type: "character varying(10)", maxLength: 10, nullable: true);
            migrationBuilder.AddColumn<string>(name: "REFERENCE_TEXT", table: "CRM_ISCORE_INQUIRIES", type: "character varying(60)", maxLength: 60, nullable: true);
            migrationBuilder.Sql("""
                UPDATE "CRM_ISCORE_INQUIRIES" i SET "MODULE_CODE" = 'LND', "REFERENCE_TEXT" = l."LOAN_NUMBER"
                  FROM "LND_LOANS" l WHERE l."LOAN_ID" = i."REFERENCE_ID";
                UPDATE "ADM_MODULE_SETTINGS" SET "MODULE_CODE" = 'CRM', "SETTING_CODE" = 'CRM.ISCORE_MODE' WHERE "SETTING_CODE" = 'LND.ISCORE_MODE';
                UPDATE "ADM_MODULE_SETTING_HISTORY" SET "SETTING_CODE" = 'CRM.ISCORE_MODE' WHERE "SETTING_CODE" = 'LND.ISCORE_MODE';
                DELETE FROM "LND_PARAMETER_VALUES" WHERE "PARAMETER_CODE" = 'LND.ISCORE_VALID_DAYS';
                UPDATE "ADM_MODULE_SETTINGS" SET "MODULE_CODE" = 'LND', "SETTING_CODE" = 'LND.CONSENTS_BEFORE_CREDIT' WHERE "SETTING_CODE" = 'CRM.CONSENTS_BEFORE_CREDIT';
                UPDATE "ADM_MODULE_SETTING_HISTORY" SET "SETTING_CODE" = 'LND.CONSENTS_BEFORE_CREDIT' WHERE "SETTING_CODE" = 'CRM.CONSENTS_BEFORE_CREDIT';
                """);
            migrationBuilder.CreateIndex(name: "IX_CRM_ISCORE_INQUIRIES_MODULE_CODE_REFERENCE_ID", table: "CRM_ISCORE_INQUIRIES", columns: ["MODULE_CODE", "REFERENCE_ID"]);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_CRM_ISCORE_INQUIRIES_MODULE_CODE_REFERENCE_ID", table: "CRM_ISCORE_INQUIRIES");
            migrationBuilder.DropColumn(name: "MODULE_CODE", table: "CRM_ISCORE_INQUIRIES");
            migrationBuilder.DropColumn(name: "REFERENCE_TEXT", table: "CRM_ISCORE_INQUIRIES");
            migrationBuilder.RenameColumn(name: "REFERENCE_ID", table: "CRM_ISCORE_INQUIRIES", newName: "LOAN_ID");
            migrationBuilder.Sql("""
                ALTER TABLE "CRM_ISCORE_INQUIRIES" RENAME CONSTRAINT "PK_CRM_ISCORE_INQUIRIES" TO "PK_LND_ISCORE_INQUIRIES";
                ALTER INDEX "IX_CRM_ISCORE_INQUIRIES_CLIENT_ID" RENAME TO "IX_LND_ISCORE_INQUIRIES_CLIENT_ID";
                """);
            migrationBuilder.RenameTable(name: "CRM_ISCORE_INQUIRIES", newName: "LND_ISCORE_INQUIRIES");
            migrationBuilder.CreateIndex(name: "IX_LND_ISCORE_INQUIRIES_LOAN_ID", table: "LND_ISCORE_INQUIRIES", column: "LOAN_ID");
        }
    }
}
